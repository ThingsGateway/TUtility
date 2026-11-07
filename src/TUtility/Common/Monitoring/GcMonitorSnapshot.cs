namespace TUtility;

/// <summary>不触发回收的运行时统计；最近回收字段来自运行时已完成的回收。</summary>
public sealed class GcMonitorSnapshot
{
    /// <summary>当前托管对象占用估计值。</summary>
    public long ManagedBytes { get; init; }
    /// <summary>进程累计托管分配量，使用低开销的非精确计数。</summary>
    public long TotalAllocatedBytes { get; init; }
    /// <summary>相邻服务器采样间每秒托管分配量，首次采样为空。</summary>
    public double? AllocationBytesPerSecond { get; init; }
    /// <summary>各代累计回收次数，依次为零、一、二代。</summary>
    public int[] CollectionCounts { get; init; } = [];
    /// <summary>最近一次回收后的堆总大小。</summary>
    public long HeapSizeBytes { get; init; }
    /// <summary>最近一次回收后的碎片总量。</summary>
    public long FragmentedBytes { get; init; }
    /// <summary>最近一次回收记录的已提交内存。</summary>
    public long CommittedBytes { get; init; }
    /// <summary>回收器记录的主机内存负载。</summary>
    public long MemoryLoadBytes { get; init; }
    /// <summary>触发高内存负载判定的阈值。</summary>
    public long HighMemoryLoadThresholdBytes { get; init; }
    /// <summary>回收器可用的内存总量，可能受容器或硬限制约束。</summary>
    public long TotalAvailableMemoryBytes { get; init; }
    /// <summary>最近一次回收中晋升的总字节数。</summary>
    public long PromotedBytes { get; init; }
    /// <summary>最近一次回收观察到的固定对象数量。</summary>
    public long PinnedObjectsCount { get; init; }
    /// <summary>最近一次回收后等待终结的对象数量。</summary>
    public long FinalizationPendingCount { get; init; }
    /// <summary>进程生命周期中回收暂停占用的时间百分比。</summary>
    public double PauseTimePercentage { get; init; }
    /// <summary>进程累计回收暂停耗时。</summary>
    public double TotalPauseMilliseconds { get; init; }
    /// <summary>当前观察窗口内单次回收的最大暂停总耗时。</summary>
    public double MaxObservedPauseMilliseconds { get; init; }
    /// <summary>最近一次完成回收的标识，零表示尚无记录。</summary>
    public long Index { get; init; }
    /// <summary>最近一次完成回收的最高代数。</summary>
    public int Generation { get; init; }
    /// <summary>最近一次回收是否并发。</summary>
    public bool Concurrent { get; init; }
    /// <summary>最近一次回收是否压缩。</summary>
    public bool Compacted { get; init; }
    /// <summary>最近一次回收的各暂停阶段。</summary>
    public double[] PauseDurationsMilliseconds { get; init; } = [];
    /// <summary>当前延迟模式名称。</summary>
    public string LatencyMode { get; init; } = string.Empty;
    /// <summary>大对象堆的当前压缩模式。</summary>
    public string LohCompactionMode { get; init; } = string.Empty;
    /// <summary>零至二代、大对象堆和固定对象堆的最近回收前后统计。</summary>
    public GcGenerationSnapshot[] Generations { get; init; } = [];
    /// <summary>最多保留三十二条被采样观察到的回收，无法代表完整事件流。</summary>
    public GcObservedCollection[] ObservedCollections { get; init; } = [];
}

/// <summary>单个堆分区的最近回收前后容量，单位为字节。</summary>
public sealed record GcGenerationSnapshot(
    string Name, long SizeBeforeBytes, long SizeAfterBytes,
    long FragmentationBeforeBytes, long FragmentationAfterBytes);

/// <summary>采样观察到的已完成回收；观察时间不是实际回收发生时间。</summary>
public sealed record GcObservedCollection(
    long Index, DateTimeOffset ObservedAt, int Generation, bool Concurrent, bool Compacted,
    long HeapSizeBytes, long PromotedBytes, double PauseMilliseconds);
