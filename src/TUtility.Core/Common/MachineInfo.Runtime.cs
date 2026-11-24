using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace TUtility;

/// <summary>共享按需采样与手动回收入口；无后台采样线程，不持有进程句柄或无界历史。</summary>
public partial class MachineInfo
{
    /// <summary>GC 认为“内存吃紧”的阈值。单位：MB</summary>
    [DisplayName("GC高内存阈值")]
    public UInt64 HighMemoryLoadThreshold { get; set; }

    /// <summary>GC 可用内存上限。单位：MB</summary>
    [DisplayName("GC可用内存上限")]
    public UInt64 TotalAvailableMemory { get; set; }

    /// <summary>当前托管堆容量。单位：MB</summary>
    [DisplayName("托管堆容量")]
    public UInt64 HeapSize { get; set; }

    /// <summary>托管堆已用内存。单位：MB</summary>
    [DisplayName("托管堆已用")]
    public UInt64 TotalMemory { get; set; }

    /// <summary>托管堆碎片大小。单位：MB</summary>
    [DisplayName("托管堆碎片")]
    public UInt64 FragmentedBytes { get; set; }

    /// <summary>GC识别可用内存。单位：MB</summary>
    [DisplayName("GC识别可用内存")]
    public UInt64 GCAvailableMemory { get; set; }

    /// <summary>GC 已提交的内存。单位：MB</summary>
    [DisplayName("GC已提交内存")]
    public UInt64 CommittedBytes { get; set; }

    /// <summary>GC 累计分配的托管内存。单位：MB</summary>
    [DisplayName("GC累计分配")]
    public UInt64 TotalAllocatedBytes { get; set; }
#if NET8_0_OR_GREATER
    /// <summary>GC 暂停累计时间。单位：毫秒</summary>
    [DisplayName("GC累计暂停时间")]
    public UInt64 TotalPauseDurationMs { get; set; }
#endif
    /// <summary>GC 代0收集次数</summary>
    [DisplayName("GC Gen0 次数")]
    public Int32 GcGen0Count { get; set; }

    /// <summary>GC 代1收集次数</summary>
    [DisplayName("GC Gen1 次数")]
    public Int32 GcGen1Count { get; set; }

    /// <summary>GC 代2收集次数</summary>
    [DisplayName("GC Gen2 次数")]
    public Int32 GcGen2Count { get; set; }

    /// <summary>Server GC 是否启用</summary>
    [DisplayName("是否使用Server GC")]
    public Boolean IsServerGC { get; set; }

    /// <summary>GC 延迟模式</summary>
    [DisplayName("GC延迟模式")]
    public GCLatencyMode? GCLatencyMode { get; set; }

    /// <summary>GC 固定对象数</summary>
    [DisplayName("固定对象数")]
    public Int64 PinnedObjectsCount { get; set; }

    /// <summary>终结队列挂起对象数</summary>
    [DisplayName("终结挂起数")]
    public Int64 FinalizationPendingCount { get; set; }




    /// <summary>进程虚拟内存使用量。单位：MB</summary>
    [DisplayName("虚拟内存")]
    public UInt64 VirtualMemory { get; set; }

    /// <summary>进程私有内存使用量。单位：MB</summary>
    [DisplayName("私有内存")]
    public UInt64 PrivateMemory { get; set; }

    /// <summary>进程峰值工作集。单位：MB</summary>
    [DisplayName("峰值工作集")]
    public UInt64 PeakWorkingSet { get; set; }

    /// <summary>进程当前工作集。单位：MB</summary>
    [DisplayName("当前工作集")]
    public UInt64 WorkingSet { get; set; }

    /// <summary>进程CPU占用率</summary>
    [DisplayName("进程CPU占用率")]
    public Double ProcessCpuRate { get; set; }

    /// <summary>所有客户端共用三十秒内的同一快照。</summary>
    private readonly object _sampleSync = new();
    /// <summary>仅保留最近三十二次观察到的回收。</summary>
    private readonly SortedDictionary<long, GcObservedCollection> _observed = new();
    /// <summary>回收记录仅在集合变化时重建数组。</summary>
    private GcObservedCollection[] _observedSnapshot = [];
    /// <summary>主机、进程和回收器由同一个时间缓存向所有客户端提供。</summary>
    private readonly ExpiringDictionary<string, SystemMonitorSnapshot> _runtimeCache = new(30, StringComparer.Ordinal);
    /// <summary>采样间隔和分配速率共用单调时钟。</summary>
    private long _sampleTimestamp;
    /// <summary>上一次采样时的进程处理器耗时。</summary>
    private TimeSpan _processorTime;
    /// <summary>上一次采样时的累计分配量。</summary>
    private long _allocatedBytes;
    /// <summary>手动 GC 更新运行时回执时仍复用三十秒内的主机资源，避免额外硬件采集。</summary>
    private SystemInfoOutput? _systemInfo;
    /// <summary>主机资源期限独立于 GC 回执缓存，连续回收不会延长旧硬件读数。</summary>
    private long _systemInfoTimestamp;
    /// <summary>手动回收独占入口，不为重复请求建立等待队列。</summary>
    private static int _collecting;
    /// <summary>上一次手动回收开始时间，用于十秒冷却。</summary>
    private static long _lastCollectionTimestamp;
    /// <summary>环境配置只读取一次，不扫描环境变量或文件内容。</summary>
    private readonly Lazy<RuntimeEnvironmentSnapshot> _environment = new(CreateEnvironment);

    /// <summary>三十秒内并发请求复用轻量快照，显式资源刷新会替换缓存。</summary>
    public SystemMonitorSnapshot GetRuntimeSnapshot()
    {
        lock (_sampleSync)
        {
            _stopping.Token.ThrowIfCancellationRequested();
            if (_runtimeCache.TryGetValue("runtime", out var cached)) return cached;
            var snapshot = SampleRuntime();
            _runtimeCache.Set("runtime", snapshot);
            return snapshot;
        }
    }

    /// <summary>读取不包含敏感宿主信息的运行环境。</summary>
    public RuntimeEnvironmentSnapshot GetRuntimeEnvironment() => _environment.Value;

    /// <summary>验证参数后执行一次回收；不等待终结器，不保留大对象堆的临时压缩标记。</summary>
    public CollectGarbageOutput CollectGarbage(CollectGarbageInput input)
    {
        ValidateCollection(input);
        _stopping.Token.ThrowIfCancellationRequested();
        if (Interlocked.CompareExchange(ref _collecting, 1, 0) != 0)
            throw new InvalidOperationException("A manual garbage collection is already running.");

        try
        {
            var started = Stopwatch.GetTimestamp();
            var previous = Volatile.Read(ref _lastCollectionTimestamp);
            if (previous != 0 && Stopwatch.GetElapsedTime(previous, started).TotalSeconds < 10)
                throw new InvalidOperationException("Manual garbage collection is cooling down. Try again after ten seconds.");

            Volatile.Write(ref _lastCollectionTimestamp, started);
            var beforeBytes = GC.GetTotalMemory(false);
            var beforeCounts = new[] { GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2) };
            var beforePause = GC.GetTotalPauseDuration();
            var lohMode = GCSettings.LargeObjectHeapCompactionMode;
            try
            {
                if (input.CompactLoh)
                    GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                GC.Collect(input.Generation,
                    input.Mode == ManualGcMode.Forced ? GCCollectionMode.Forced : GCCollectionMode.Optimized,
                    input.Blocking, input.Compact);
            }
            finally
            {
                if (input.CompactLoh)
                    GCSettings.LargeObjectHeapCompactionMode = lohMode;
            }

            var nativeTrim = input.TrimNative && OperatingSystem.IsLinux() ? GlibcMemoryAllocator.Trim() : null;
            lock (_memorySync) _memoryCache.TryRemove("memory");
            var duration = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            var afterBytes = GC.GetTotalMemory(false);
            var changes = new[]
            {
                GC.CollectionCount(0) - beforeCounts[0],
                GC.CollectionCount(1) - beforeCounts[1],
                GC.CollectionCount(2) - beforeCounts[2]
            };
            var pause = (GC.GetTotalPauseDuration() - beforePause).TotalMilliseconds;
            SystemMonitorSnapshot snapshot;
            lock (_sampleSync)
            {
                _stopping.Token.ThrowIfCancellationRequested();
                snapshot = SampleRuntime();
                _runtimeCache.Set("runtime", snapshot);
            }
            return new CollectGarbageOutput(DateTimeOffset.UtcNow, changes.Any(count => count > 0),
                beforeBytes, afterBytes, beforeBytes - afterBytes, duration, pause, changes, snapshot, nativeTrim);
        }
        finally
        {
            Volatile.Write(ref _collecting, 0);
        }
    }

    /// <summary>压缩只允许明确的强制阻塞操作，大对象堆压缩还要求覆盖第二代。</summary>
    private static void ValidateCollection(CollectGarbageInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Generation is < 0 or > 2 || !Enum.IsDefined(input.Mode))
            throw new ArgumentException("Invalid garbage collection generation or mode.");
        if ((input.Compact || input.CompactLoh) && (!input.Blocking || input.Mode != ManualGcMode.Forced))
            throw new ArgumentException("Compaction requires a forced blocking garbage collection.");
        if (input.CompactLoh && (input.Generation != 2 || !input.Compact))
            throw new ArgumentException("Large object heap compaction requires a compacting generation two collection.");
    }

    /// <summary>在采样锁内读取全部资源，普通读取由时间缓存控制采样频率。</summary>
    private SystemMonitorSnapshot SampleRuntime()
    {
        var timestamp = Stopwatch.GetTimestamp();
        var elapsed = _sampleTimestamp == 0 ? 0 : Stopwatch.GetElapsedTime(_sampleTimestamp, timestamp).TotalSeconds;

        using var process = Process.GetCurrentProcess();
        var now = DateTimeOffset.UtcNow;
        var cpuTime = process.TotalProcessorTime;
        var allocated = GC.GetTotalAllocatedBytes(false);
        var info = GC.GetGCMemoryInfo();
        var cpuPercent = elapsed > 0 ? Math.Clamp((cpuTime - _processorTime).TotalSeconds / elapsed / Environment.ProcessorCount * 100, 0, 100) : (double?)null;
        RefreshMemoryInfo(process, info, cpuPercent);
        ObserveCollection(info, now);
        ObserveCollection(GC.GetGCMemoryInfo(GCKind.Ephemeral), now);
        ObserveCollection(GC.GetGCMemoryInfo(GCKind.FullBlocking), now);
        ObserveCollection(GC.GetGCMemoryInfo(GCKind.Background), now);
        ThreadPool.GetAvailableThreads(out var availableWorker, out var availableIo);
        ThreadPool.GetMinThreads(out var minWorker, out var minIo);
        ThreadPool.GetMaxThreads(out var maxWorker, out var maxIo);

        var generations = new GcGenerationSnapshot[info.GenerationInfo.Length];
        for (var index = 0; index < generations.Length; index++)
        {
            var generation = info.GenerationInfo[index];
            generations[index] = new GcGenerationSnapshot(index switch { 3 => "LOH", 4 => "POH", _ => $"Gen {index}" },
                generation.SizeBeforeBytes, generation.SizeAfterBytes,
                generation.FragmentationBeforeBytes, generation.FragmentationAfterBytes);
        }

        var snapshot = new SystemMonitorSnapshot
        {
            SampledAt = now,
            ProcessId = process.Id,
            ProcessStartedAt = process.StartTime.ToUniversalTime(),
            UptimeSeconds = Math.Max(0, (now - process.StartTime.ToUniversalTime()).TotalSeconds),
            CpuPercent = cpuPercent,
            WorkingSetBytes = process.WorkingSet64,
            PrivateBytes = process.PrivateMemorySize64,
            VirtualBytes = process.VirtualMemorySize64,
            PeakWorkingSetBytes = process.PeakWorkingSet64,
            ThreadCount = process.Threads.Count,
            HandleCount = process.HandleCount,
            ThreadPoolThreads = ThreadPool.ThreadCount,
            PendingWorkItems = ThreadPool.PendingWorkItemCount,
            CompletedWorkItems = ThreadPool.CompletedWorkItemCount,
            WorkerThreads = [availableWorker, minWorker, maxWorker],
            IoThreads = [availableIo, minIo, maxIo],
            LockContentions = Monitor.LockContentionCount,
            CollectionCooldownSeconds = GetCooldownSeconds(timestamp),
            SystemInfo = SampleSystemInfo(),
            Gc = new GcMonitorSnapshot
            {
                ManagedBytes = GC.GetTotalMemory(false),
                TotalAllocatedBytes = allocated,
                AllocationBytesPerSecond = elapsed > 0 ? Math.Max(0, allocated - _allocatedBytes) / elapsed : null,
                CollectionCounts = [GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)],
                HeapSizeBytes = info.HeapSizeBytes,
                FragmentedBytes = info.FragmentedBytes,
                CommittedBytes = info.TotalCommittedBytes,
                MemoryLoadBytes = info.MemoryLoadBytes,
                HighMemoryLoadThresholdBytes = info.HighMemoryLoadThresholdBytes,
                TotalAvailableMemoryBytes = info.TotalAvailableMemoryBytes,
                PromotedBytes = info.PromotedBytes,
                PinnedObjectsCount = info.PinnedObjectsCount,
                FinalizationPendingCount = info.FinalizationPendingCount,
                PauseTimePercentage = info.PauseTimePercentage,
                TotalPauseMilliseconds = GC.GetTotalPauseDuration().TotalMilliseconds,
                MaxObservedPauseMilliseconds = _observedSnapshot.Length == 0 ? 0 : _observedSnapshot.Max(item => item.PauseMilliseconds),
                Index = info.Index,
                Generation = info.Generation,
                Concurrent = info.Concurrent,
                Compacted = info.Compacted,
                PauseDurationsMilliseconds = GetPauseDurations(info),
                LatencyMode = GCSettings.LatencyMode.ToString(),
                LohCompactionMode = GCSettings.LargeObjectHeapCompactionMode.ToString(),
                Generations = generations,
                ObservedCollections = _observedSnapshot
            }
        };
        _sampleTimestamp = timestamp;
        _processorTime = cpuTime;
        _allocatedBytes = allocated;
        return snapshot;
    }

    /// <summary>总览、顶部栏和监控页面共享这一份主机资源，避免每个客户端刷新硬件采样。</summary>
    private SystemInfoOutput SampleSystemInfo()
    {
        if (_systemInfo != null && Stopwatch.GetElapsedTime(_systemInfoTimestamp).TotalSeconds < 30) return _systemInfo;
        var machine = this;
        RefreshHostResources();
        RefreshSpeedCore();
        var disk = GetDiskInfo();
        _systemInfo = new SystemInfoOutput
        {
            CpuPercent = machine.CpuRate * 100,
            MemoryPercent = machine.Memory > 0 ? (double)(machine.Memory - Math.Min(machine.Memory, machine.AvailableMemory)) / machine.Memory * 100 : 0,
            MemoryUsed = machine.Memory - Math.Min(machine.Memory, machine.AvailableMemory),
            MemoryTotal = machine.Memory,
            Uptime = FormatUptime(TimeSpan.FromMilliseconds(Runtime.TickCount64)),
            ProcessUptime = FormatUptime(TimeSpan.FromMilliseconds(Runtime.AppTickCount64)),
            ProcessMemory = machine.WorkingSet,
            ProcessCpuPercent = machine.ProcessCpuRate * 100,
            GcMemory = machine.TotalMemory,
            DownlinkSpeed = machine.DownlinkSpeed,
            UplinkSpeed = machine.UplinkSpeed,
            DiskPercent = disk.Percent,
            DiskName = disk.Name,
            DiskUsed = disk.Used,
            DiskTotal = disk.Total,
            SystemDiskTotal = disk.SystemTotal,
            SystemDiskUsed = disk.SystemUsed
        };
        _systemInfoTimestamp = Stopwatch.GetTimestamp();
        return _systemInfo;
    }

    /// <summary>只读取本机固定磁盘容量，不遍历任何数据目录。</summary>
    private static (double Percent, string? Name, ulong Used, ulong Total, ulong SystemTotal, ulong SystemUsed) GetDiskInfo()
    {
        try
        {
            var root = Path.GetPathRoot(AppContext.BaseDirectory);
            if (string.IsNullOrEmpty(root)) return (0, null, 0, 0, 0, 0);
            var drive = new DriveInfo(root);
            if (!drive.IsReady) return (0, null, 0, 0, 0, 0);
            var total = (ulong)(drive.TotalSize / 1024 / 1024);
            var used = total - (ulong)(drive.AvailableFreeSpace / 1024 / 1024);
            ulong systemTotal = 0;
            ulong systemUsed = 0;
            foreach (var item in DriveInfo.GetDrives())
            {
                if (item.DriveType != DriveType.Fixed || !item.IsReady) continue;
                systemTotal += (ulong)(item.TotalSize / 1024 / 1024);
                systemUsed += (ulong)((item.TotalSize - item.AvailableFreeSpace) / 1024 / 1024);
            }
            return (total > 0 ? (double)used / total * 100 : 0, drive.Name.TrimEnd('\\', ':'), used, total, systemTotal, systemUsed);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (0, null, 0, 0, 0, 0);
        }
    }

    /// <summary>为共享系统资源接口保留其运行时长显示单位。</summary>
    private static string FormatUptime(TimeSpan uptime)
    {
        if (uptime.TotalDays >= 1) return $"{(int)uptime.TotalDays}天 {uptime.Hours}小时 {uptime.Minutes}分钟";
        if (uptime.TotalHours >= 1) return $"{(int)uptime.TotalHours}小时 {uptime.Minutes}分钟";
        return $"{(int)uptime.TotalMinutes}分钟";
    }

    /// <summary>按运行时回收标识去重，观察时间不冒充真实事件时间。</summary>
    private void ObserveCollection(GCMemoryInfo info, DateTimeOffset now)
    {
        if (info.Index <= 0 || _observed.ContainsKey(info.Index)
            || (_observed.Count == 32 && info.Index < _observed.First().Key)) return;
        var pause = 0d;
        foreach (var duration in info.PauseDurations) pause += duration.TotalMilliseconds;
        _observed.Add(info.Index, new GcObservedCollection(info.Index, now, info.Generation,
            info.Concurrent, info.Compacted, info.HeapSizeBytes, info.PromotedBytes, pause));
        if (_observed.Count > 32) _observed.Remove(_observed.First().Key);
        _observedSnapshot = _observed.Values.Reverse().ToArray();
    }

    /// <summary>将运行时只读暂停阶段转换成可序列化的毫秒数组。</summary>
    private static double[] GetPauseDurations(GCMemoryInfo info)
    {
        var values = new double[info.PauseDurations.Length];
        for (var index = 0; index < values.Length; index++) values[index] = info.PauseDurations[index].TotalMilliseconds;
        return values;
    }

    /// <summary>剩余冷却使用单调时钟，避免系统时间校准影响限频。</summary>
    private static double GetCooldownSeconds(long timestamp)
    {
        var previous = Volatile.Read(ref _lastCollectionTimestamp);
        return previous == 0 ? 0 : Math.Max(0, 10 - Stopwatch.GetElapsedTime(previous, timestamp).TotalSeconds);
    }

    /// <summary>只公开回收器数值配置，不将任意运行时对象或宿主秘密带入响应。</summary>
    private static RuntimeEnvironmentSnapshot CreateEnvironment()
    {
        var configuration = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in GC.GetConfigurationVariables())
        {
            if (pair.Value is bool or int or uint or long or ulong or double)
                configuration[pair.Key] = Convert.ToString(pair.Value, CultureInfo.InvariantCulture) ?? string.Empty;
        }
        return new RuntimeEnvironmentSnapshot
        {
            Framework = RuntimeInformation.FrameworkDescription,
            RuntimeVersion = Environment.Version.ToString(),
            OperatingSystem = RuntimeInformation.OSDescription,
            OsArchitecture = RuntimeInformation.OSArchitecture.ToString(),
            ProcessArchitecture = RuntimeInformation.ProcessArchitecture.ToString(),
            ProcessorCount = Environment.ProcessorCount,
            ServerGc = GCSettings.IsServerGC,
            DynamicCodeSupported = RuntimeFeature.IsDynamicCodeSupported,
            GcConfiguration = configuration
        };
    }
}
