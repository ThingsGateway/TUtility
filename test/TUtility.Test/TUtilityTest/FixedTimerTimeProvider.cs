namespace TUtility.Test.CommonTest;

/// <summary>固定单个调度器的时钟，精确验证不同时间基准和周期边界。</summary>
internal sealed class FixedTimerTimeProvider(DateTimeOffset now) : TimeProvider
{
    /// <summary>调度器重复读时仍返回同一时刻。</summary>
    public override DateTimeOffset GetUtcNow() => now;
}
