namespace TUtility;

/// <summary>按需生成的进程资源快照；所有容量均使用字节，耗时使用毫秒。</summary>
public sealed class SystemMonitorSnapshot
{
    /// <summary>服务器采样时间。</summary>
    public DateTimeOffset SampledAt { get; init; }
    /// <summary>进程标识，用于前端识别宿主重启并清除旧历史。</summary>
    public int ProcessId { get; init; }
    /// <summary>进程启动时间，与进程标识共同构成实例身份。</summary>
    public DateTimeOffset ProcessStartedAt { get; init; }
    /// <summary>进程持续运行的秒数。</summary>
    public double UptimeSeconds { get; init; }
    /// <summary>相对可用逻辑处理器数归一化的进程使用率，首次采样为空。</summary>
    public double? CpuPercent { get; init; }
    /// <summary>当前物理驻留内存。</summary>
    public long WorkingSetBytes { get; init; }
    /// <summary>平台提供的进程私有内存统计，不能作为跨平台的私有驻留量。</summary>
    public long PrivateBytes { get; init; }
    /// <summary>当前虚拟地址空间占用。</summary>
    public long VirtualBytes { get; init; }
    /// <summary>进程工作集峰值。</summary>
    public long PeakWorkingSetBytes { get; init; }
    /// <summary>当前操作系统线程数量。</summary>
    public int ThreadCount { get; init; }
    /// <summary>当前打开的操作系统句柄数量。</summary>
    public int HandleCount { get; init; }
    /// <summary>线程池已创建线程数。</summary>
    public int ThreadPoolThreads { get; init; }
    /// <summary>线程池等待执行的工作项。</summary>
    public long PendingWorkItems { get; init; }
    /// <summary>进程启动以来已完成的线程池工作项。</summary>
    public long CompletedWorkItems { get; init; }
    /// <summary>线程池可用、最小与最大工作线程。</summary>
    public int[] WorkerThreads { get; init; } = [];
    /// <summary>线程池可用、最小与最大异步输入输出线程。</summary>
    public int[] IoThreads { get; init; } = [];
    /// <summary>进程累计的托管锁竞争次数。</summary>
    public long LockContentions { get; init; }
    /// <summary>托管内存和回收器统计。</summary>
    public GcMonitorSnapshot Gc { get; init; } = new();
    /// <summary>最近一次手动回收后的剩余冷却秒数。</summary>
    public double CollectionCooldownSeconds { get; init; }
    /// <summary>与总览和顶部栏共用的主机资源采样。</summary>
    public SystemInfoOutput SystemInfo { get; init; } = new();
}
