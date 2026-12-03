namespace TUtility.Test.CommonTest;

/// <summary>由日志来源格式化这一真实调用边界暂停生产者，事件及取消令牌均由测试持有。</summary>
internal sealed class BlockingLogSource(TaskCompletionSource entered, ManualResetEventSlim release, CancellationToken cancellationToken)
{
    /// <summary>通知已通过日志前置检查，再等待测试完成并发释放；超时避免失败测试遗留阻塞线程。</summary>
    public override string ToString()
    {
        entered.TrySetResult();
        if (!release.Wait(TimeSpan.FromSeconds(10), cancellationToken))
            throw new TimeoutException("Log source formatting was not released.");
        return nameof(BlockingLogSource);
    }
}
