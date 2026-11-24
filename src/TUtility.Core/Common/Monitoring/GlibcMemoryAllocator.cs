using System.Diagnostics;
using System.Runtime.InteropServices;

namespace TUtility;

/// <summary>通过分配器公开接口读取逻辑空间及手动归还空闲页，不扫描内部地址或创建后台任务。</summary>
internal static partial class GlibcMemoryAllocator
{
    /// <summary>仅在 Linux glibc 提供接口时报告有效读数，其他平台保留缺测状态。</summary>
    internal static NativeAllocatorSnapshot ReadSnapshot()
    {
        if (!OperatingSystem.IsLinux()) return new() { Source = "glibc mallinfo2" };
        try
        {
            var info = MallInfo();
            return new()
            {
                Status = HealthReadStatus.Ok,
                Source = "glibc mallinfo2",
                ArenaBytes = checked((long)info.Arena),
                MappedBytes = checked((long)info.MappedBytes),
                TotalBytes = checked((long)info.Arena + (long)info.MappedBytes),
                InUseBytes = checked((long)info.InUseBytes + (long)info.MappedBytes),
                FreeBytes = checked((long)info.FreeBytes),
                MainHeapTopFreeBytes = checked((long)info.MainHeapTopFreeBytes)
            };
        }
        catch (DllNotFoundException) { return new() { Source = "glibc mallinfo2" }; }
        catch (EntryPointNotFoundException) { return new() { Source = "glibc mallinfo2" }; }
        catch (BadImageFormatException) { return new() { Source = "glibc mallinfo2" }; }
        catch (OverflowException) { return new() { Status = HealthReadStatus.Failed, Source = "glibc mallinfo2" }; }
    }

    /// <summary>仅由显式手动回收调用；不强制清空在用块，返回原生结果和调用两侧的独立实测值。</summary>
    internal static NativeMemoryTrimResult Trim()
    {
        var before = ReadSnapshot();
        if (before.Status != HealthReadStatus.Ok)
            return new(before.Status, null, null, null, before, before);
        using var process = Process.GetCurrentProcess();
        var beforeWorkingSet = process.WorkingSet64;
        try
        {
            var released = MallocTrim(0) != 0;
            process.Refresh();
            var afterWorkingSet = process.WorkingSet64;
            return new(HealthReadStatus.Ok, released, beforeWorkingSet, afterWorkingSet, before, ReadSnapshot());
        }
        catch (DllNotFoundException) { return new(HealthReadStatus.Unsupported, null, beforeWorkingSet, null, before, ReadSnapshot()); }
        catch (EntryPointNotFoundException) { return new(HealthReadStatus.Unsupported, null, beforeWorkingSet, null, before, ReadSnapshot()); }
        catch (BadImageFormatException) { return new(HealthReadStatus.Unsupported, null, beforeWorkingSet, null, before, ReadSnapshot()); }
    }

    /// <summary>使用指针宽度字段接收 glibc 公开统计，避免读取分配器私有布局。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("libc.so.6", EntryPoint = "mallinfo2")]
    private static partial GlibcMallInfo MallInfo();

    /// <summary>请求归还当前可释放的整页，零填充参数允许分配器尽量缩小保留空间。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("libc.so.6", EntryPoint = "malloc_trim")]
    private static partial int MallocTrim(nuint padding);
}
