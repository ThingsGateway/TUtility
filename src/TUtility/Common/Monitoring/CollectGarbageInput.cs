using System.Text.Json.Serialization;

namespace TUtility;

/// <summary>手动回收的明确操作参数，不执行终结器等待。</summary>
public sealed class CollectGarbageInput
{
    /// <summary>允许回收的最高代数，取值为零至二。</summary>
    public int Generation { get; set; } = 2;
    /// <summary>优化模式允许运行时跳过无收益的回收。</summary>
    public ManualGcMode Mode { get; set; } = ManualGcMode.Optimized;
    /// <summary>是否使用阻塞回收。</summary>
    public bool Blocking { get; set; } = true;
    /// <summary>是否压缩托管堆，只允许强制阻塞回收。</summary>
    public bool Compact { get; set; }
    /// <summary>是否在本次全代阻塞回收中压缩大对象堆。</summary>
    public bool CompactLoh { get; set; }
    /// <summary>回收后尝试向系统归还 Linux glibc 分配器的空闲页，默认不执行。</summary>
    public bool TrimNative { get; set; }
}

/// <summary>手动回收模式使用名称进行接口序列化。</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ManualGcMode>))]
public enum ManualGcMode
{
    /// <summary>由运行时决定是否值得回收。</summary>
    Optimized,
    /// <summary>要求运行时执行指定代数的回收。</summary>
    Forced
}

/// <summary>手动回收前后的实际统计，负的释放量表示期间分配超过回收量。</summary>
public sealed record CollectGarbageOutput(
    DateTimeOffset CompletedAt, bool CollectionObserved, long BeforeManagedBytes,
    long AfterManagedBytes, long ReleasedBytes, double DurationMilliseconds,
    double PauseMilliseconds, int[] CollectionCountChanges, SystemMonitorSnapshot Snapshot,
    NativeMemoryTrimResult? NativeTrim);
