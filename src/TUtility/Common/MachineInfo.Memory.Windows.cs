using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace TUtility;

/// <summary>只查询当前工作集中已经驻留的页面，不触碰未驻留映射以免诊断自身引发缺页。</summary>
public partial class MachineInfo
{
    /// <summary>工作集页表最多容纳四百万页；本机缓冲至多约三十二 MiB，采样结束立即释放。</summary>
    private const int MaximumPages = 4 * 1024 * 1024;

    /// <summary>同步借用独立虚拟分配的页表并在退出时释放，避免托管大数组与进程堆保留；仅在页序异常时排序。</summary>
    [SupportedOSPlatform("windows")]
    internal static unsafe ProcessMemoryBreakdown ReadWindowsMappings()
    {
        const string source = "QueryWorkingSet / VirtualQuery";
        var started = Stopwatch.GetTimestamp();
        var handle = new IntPtr(-1);
        var capacity = 65536;
        var buffer = VirtualAlloc(IntPtr.Zero, checked((nuint)((capacity + 1) * IntPtr.Size)), 0x3000, 0x04);
        if (buffer == IntPtr.Zero) return new() { Status = HealthReadStatus.Failed, Source = source };
        try
        {
            Span<nuint> pages;
            while (true)
            {
                pages = new Span<nuint>((void*)buffer, capacity + 1);
                pages[0] = 0;
                if (QueryWorkingSet(handle, buffer, checked((uint)(pages.Length * IntPtr.Size)))) break;
                var error = Marshal.GetLastPInvokeError();
                if (error != 24 || capacity == MaximumPages)
                    return new() { Status = error == 5 ? HealthReadStatus.Denied : HealthReadStatus.Failed, Source = source, Truncated = error == 24 };
                if (Stopwatch.GetElapsedTime(started).TotalSeconds > 2)
                    return new() { Status = HealthReadStatus.Failed, Source = source, Truncated = true };
                capacity = (int)Math.Min(MaximumPages, Math.Max((long)capacity * 2, (long)pages[0] + 1024));
                VirtualFree(buffer, 0, 0x8000);
                buffer = VirtualAlloc(IntPtr.Zero, checked((nuint)((capacity + 1) * IntPtr.Size)), 0x3000, 0x04);
                if (buffer == IntPtr.Zero) return new() { Status = HealthReadStatus.Failed, Source = source };
            }
            var count = (int)Math.Min(pages[0], (nuint)capacity);
            for (var index = 2; index <= count; index++)
            {
                if (pages[index - 1] <= pages[index]) continue;
                pages.Slice(1, count).Sort();
                break;
            }
            var totals = new MemoryMappingAccumulator();
            var names = new Dictionary<nuint, string>();
            var fileName = new char[1024];
            var pageBytes = Environment.SystemPageSize;
            var regionStructureSize = (nuint)Marshal.SizeOf<MemoryRegion>();
            nuint regionEnd = 0;
            MemoryRegion region = default;
            var kind = "Other";
            var name = string.Empty;
            var executable = false;
            long resident = 0, privateResident = 0;
            for (var index = 1; index <= count; index++)
            {
                if ((index & 1023) == 0 && Stopwatch.GetElapsedTime(started).TotalSeconds > 2)
                    return totals.Complete(source, false, false, null, false);
                var entry = pages[index];
                var address = (entry >> 12) << 12;
                if (address >= regionEnd)
                {
                    if (resident > 0) totals.Add(kind, name, resident, privateResident, null, executable);
                    resident = privateResident = 0;
                    if (VirtualQuery((IntPtr)address, out region, regionStructureSize) == 0)
                    {
                        regionEnd = address + (nuint)pageBytes;
                        kind = "Other"; name = string.Empty; executable = false;
                    }
                    else
                    {
                        regionEnd = (nuint)region.BaseAddress + region.RegionSize;
                        kind = region.Type switch { 0x1000000 => "Image", 0x40000 => "MappedFile", 0x20000 => "Anonymous", _ => "Other" };
                        executable = (region.Protect & 0xf0) != 0;
                        name = string.Empty;
                        if (kind is "Image" or "MappedFile")
                        {
                            var allocation = (nuint)region.AllocationBase;
                            if (!names.TryGetValue(allocation, out name))
                            {
                                var length = GetMappedFileName(handle, region.BaseAddress, fileName, fileName.Length);
                                name = length > 0 && length < fileName.Length
                                    ? MemoryMappingAccumulator.FileName(fileName.AsSpan(0, (int)length)) : string.Empty;
                                if (names.Count < 4096) names[allocation] = name;
                            }
                            if (kind == "MappedFile" && (name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
                                kind = "Image";
                        }
                    }
                }
                resident += pageBytes;
                if ((entry & 0x100) == 0) privateResident += pageBytes;
            }
            if (resident > 0) totals.Add(kind, name, resident, privateResident, null, executable);
            return totals.Complete(source, true, false, null, false);
        }
        finally { if (buffer != IntPtr.Zero) VirtualFree(buffer, 0, 0x8000); }
    }

    /// <summary>内核返回的地址区间，仅用于分类，不读取映射内容。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryRegion
    {
        /// <summary>区间起点和原始分配基址。</summary>
        public IntPtr BaseAddress, AllocationBase;
        /// <summary>分配时的访问保护。</summary>
        public uint AllocationProtect;
        /// <summary>区间的虚拟长度，不能当作物理驻留量。</summary>
        public nuint RegionSize;
        /// <summary>提交状态、当前保护和映射类型。</summary>
        public uint State, Protect, Type;
    }

    /// <summary>取得当前进程已驻留的页表，不要求提升权限。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryWorkingSet(IntPtr process, IntPtr entries, uint size);

    /// <summary>取得地址区间的类型，不触发目标页调入。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernel32.dll")]
    private static extern nuint VirtualQuery(IntPtr address, out MemoryRegion information, nuint size);

    /// <summary>临时页表使用独立虚拟分配，释放后不滞留在进程堆或托管大对象堆中。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernel32.dll")]
    private static extern IntPtr VirtualAlloc(IntPtr address, nuint size, uint allocationType, uint protect);

    /// <summary>按分配基址一次释放整个临时页表，不保留后台缓冲。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool VirtualFree(IntPtr address, nuint size, uint freeType);

    /// <summary>读取映射文件名，响应仅保留其最后一个路径片段。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("psapi.dll", EntryPoint = "GetMappedFileNameW", CharSet = CharSet.Unicode)]
    private static extern uint GetMappedFileName(IntPtr process, IntPtr address, [Out] char[] name, int size);
}
