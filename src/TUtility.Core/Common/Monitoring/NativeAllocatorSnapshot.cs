namespace TUtility;

/// <summary>Linux glibc 分配器的逻辑空间统计，与进程驻留量有重叠且不能据此推算业务对象大小。</summary>
public sealed class NativeAllocatorSnapshot
{
    /// <summary>平台缺少原生接口时明确表示未提供。</summary>
    public HealthReadStatus Status { get; init; } = HealthReadStatus.Unsupported;
    /// <summary>标识原生统计接口，不包含地址或部署路径。</summary>
    public string Source { get; init; } = "native allocator";
    /// <summary>glibc 取得的总空间，不表示物理驻留。</summary>
    public long? TotalBytes { get; init; }
    /// <summary>分配器登记的在用空间，包含线程缓存和元数据。</summary>
    public long? InUseBytes { get; init; }
    /// <summary>glibc 空闲链表和堆尾保留空间，不保证全部驻留或可立即归还。</summary>
    public long? FreeBytes { get; init; }
    /// <summary>glibc arena 从系统取得的空间，已经包含在总量中。</summary>
    public long? ArenaBytes { get; init; }
    /// <summary>glibc 直接映射的大块空间，包含在总量和在用量中。</summary>
    public long? MappedBytes { get; init; }
    /// <summary>主 arena 堆尾空闲量，不能代表所有 arena 可归还的页面。</summary>
    public long? MainHeapTopFreeBytes { get; init; }
}
