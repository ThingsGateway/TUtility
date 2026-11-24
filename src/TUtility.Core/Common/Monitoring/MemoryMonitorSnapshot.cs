namespace TUtility;

/// <summary>按进程、映射和内核计费范围分别呈现内存，不将工作集与托管对象差值当作原生分配。</summary>
public sealed class MemoryMonitorSnapshot
{
    /// <summary>进程身份用于拒绝重启前返回的旧内存明细。</summary>
    public int ProcessId { get; init; }
    /// <summary>进程启动时刻与标识共同区分重新启动和标识复用。</summary>
    public DateTimeOffset ProcessStartedAt { get; init; }
    /// <summary>此次按需读取的完成时刻。</summary>
    public DateTimeOffset SampledAt { get; init; }
    /// <summary>查询耗时包含映射与容器计费读取。</summary>
    public double DurationMilliseconds { get; init; }
    /// <summary>当前进程实际驻留物理页，可能包含共享页。</summary>
    public long WorkingSetBytes { get; init; }
    /// <summary>当前进程的虚拟地址空间，不能当作物理占用。</summary>
    public long VirtualBytes { get; init; }
    /// <summary>与物理驻留口径不同的私有内存统计。</summary>
    public long PrivateBytes { get; init; }
    /// <summary>采样时的托管对象总量，包含在进程内存中。</summary>
    public long ManagedBytes { get; init; }
    /// <summary>最近完成回收报告的托管堆提交量，不表示托管堆驻留量。</summary>
    public long GcCommittedBytes { get; init; }
    /// <summary>累计参与 JIT 的中间语言字节，不代表生成的本机代码大小；无动态代码时不提供。</summary>
    public long? JittedIlBytes { get; init; }
    /// <summary>累计完成 JIT 的方法数量，不能换算为本机代码内存。</summary>
    public long? JittedMethods { get; init; }
    /// <summary>原生分配器的在用和空闲逻辑空间，不与驻留映射相加。</summary>
    public NativeAllocatorSnapshot Allocator { get; init; } = new();
    /// <summary>映射只读查询的状态和实际驻留分类。</summary>
    public ProcessMemoryBreakdown Mappings { get; init; } = new();
    /// <summary>当前进程所属容器控制组的计费，不冒充单进程占用。</summary>
    public ContainerMemorySnapshot Container { get; init; } = new();
    /// <summary>整机缓存和内核内存，不属于当前进程的独占分配。</summary>
    public HealthMetric[] Host { get; init; } = [];
}
