using System.Diagnostics;
using System.Runtime;
using System.Runtime.CompilerServices;

namespace TUtility;

/// <summary>仅在查看内存页时采集映射和内核统计，三十秒内复用单份快照且不触发 GC。</summary>
public partial class MachineInfo
{
    /// <summary>串行合并并发采样，不为每个浏览器重复遍历页表。</summary>
    private readonly object _memorySync = new();
    /// <summary>诊断快照过期后释放，不保存映射历史或长期进程句柄。</summary>
    private readonly ExpiringDictionary<string, MemoryMonitorSnapshot> _memoryCache = new(30, StringComparer.Ordinal);

    /// <summary>各来源独立读取；权限受限的映射不妨碍进程总量与容器统计返回。</summary>
    public MemoryMonitorSnapshot GetMemorySnapshot()
    {
        lock (_memorySync)
        {
            _stopping.Token.ThrowIfCancellationRequested();
            if (_memoryCache.TryGetValue("memory", out var cached)) return cached;
            var started = TUtility.ValueStopwatch.StartNew();
            var mappings = OperatingSystem.IsLinux() ? ReadLinuxMappings()
                : OperatingSystem.IsWindows() ? ReadWindowsMappings() : new ProcessMemoryBreakdown();
            var container = OperatingSystem.IsLinux() ? ReadContainerMemory() : new ContainerMemorySnapshot();
            var host = OperatingSystem.IsLinux() ? ReadHostMemory() : [];
            var allocator = GlibcMemoryAllocator.ReadSnapshot();
            using var process = Process.GetCurrentProcess();
            var info = GC.GetGCMemoryInfo();
            var snapshot = new MemoryMonitorSnapshot
            {
                ProcessId = process.Id,
                ProcessStartedAt = process.StartTime.ToUniversalTime(),
                SampledAt = DateTimeOffset.UtcNow,
                DurationMilliseconds = started.GetElapsedTime().TotalMilliseconds,
                WorkingSetBytes = process.WorkingSet64,
                VirtualBytes = process.VirtualMemorySize64,
                PrivateBytes = process.PrivateMemorySize64,
                ManagedBytes = GC.GetTotalMemory(false),
                GcCommittedBytes = info.TotalCommittedBytes,
                JittedIlBytes = RuntimeFeature.IsDynamicCodeSupported ? JitInfo.GetCompiledILBytes() : null,
                JittedMethods = RuntimeFeature.IsDynamicCodeSupported ? JitInfo.GetCompiledMethodCount() : null,
                Mappings = mappings,
                Container = container,
                Host = host,
                Allocator = allocator
            };
            _memoryCache.Set("memory", snapshot);
            return snapshot;
        }
    }

}
