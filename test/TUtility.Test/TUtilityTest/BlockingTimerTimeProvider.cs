namespace TUtility.Test.CommonTest;

/// <summary>在回调收尾读取时间时建立屏障，验证外部重新定时与周期推进之间的竞争。</summary>
internal sealed class BlockingTimerTimeProvider : TimeProvider, IDisposable
{
    /// <summary>只阻塞被明确开启后的第一次读取，后续读取用于观测并发更新时间。</summary>
    private int _armed;

    /// <summary>由测试释放时间读取，异常路径也能结束调度线程上的等待。</summary>
    private readonly ManualResetEventSlim _release = new();

    /// <summary>表示回调收尾已进入时间读取。</summary>
    internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>表示锁外的重新定时已经进入时间读取。</summary>
    internal TaskCompletionSource ConcurrentRead { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>由首次回调开启屏障，构造和首次安排不受影响。</summary>
    internal void Arm() => Volatile.Write(ref _armed, 1);

    /// <summary>以真实时钟供时，仅在首次回调收尾处暂停读取。</summary>
    public override DateTimeOffset GetUtcNow()
    {
        var state = Interlocked.CompareExchange(ref _armed, 2, 1);
        if (state == 1)
        {
            Entered.TrySetResult();
            if (!_release.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException("Timer completion was not released.");
        }
        else if (state == 2)
        {
            ConcurrentRead.TrySetResult();
        }
        return TimeProvider.System.GetUtcNow();
    }

    /// <summary>结束屏障；重复调用便于成功和异常收尾共用。</summary>
    internal void Release() => _release.Set();

    /// <summary>测试先等待在途回调完成，再释放自己的同步资源。</summary>
    public void Dispose() => _release.Dispose();
}
