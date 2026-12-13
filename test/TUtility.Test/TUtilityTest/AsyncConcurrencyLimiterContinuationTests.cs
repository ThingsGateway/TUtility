using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>验证许可交接的异步派发、池化复用和调用方指定的上下文。</summary>
public sealed class AsyncConcurrencyLimiterContinuationTests
{
    /// <summary>进入实际挂起路径，无论登记和释放的先后顺序如何，均不得逐次分配线程池包装或内联执行续体。</summary>
    [Theory(Timeout = 30_000)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SuspendedWaiter_QueuesWithoutPerHandoffAllocation(bool timed, bool releaseFirst)
    {
        var allocated = MeasureHandoffs(timed, releaseFirst, TestContext.Current.CancellationToken);
        Assert.InRange(allocated, 0, 4_096);
    }

    /// <summary>固定在登记线程计量，预热一千次后只统计一万次释放和登记。收到通知后才消费对应结果。</summary>
    private static long MeasureHandoffs(bool timed, bool releaseFirst, CancellationToken token)
    {
        using var gate = new AsyncConcurrencyLimiter(1, 0);
        using var resumed = new ManualResetEventSlim();
        var caller = Environment.CurrentManagedThreadId;
        var ranInline = false;
        Action continuation = () =>
        {
            if (Environment.CurrentManagedThreadId == caller) ranInline = true;
            resumed.Set();
        };

        long allocated = 0;
        for (var i = 0; i < 11_000; i++)
        {
            resumed.Reset();
            var wait = timed ? default : gate.WaitAsync(token).ConfigureAwait(false).GetAwaiter();
            var timedWait = timed ? gate.WaitAsync(10_000, token).ConfigureAwait(false).GetAwaiter() : default;
            var before = GC.GetAllocatedBytesForCurrentThread();
            if (releaseFirst) gate.Release();
            if (timed) timedWait.UnsafeOnCompleted(continuation);
            else wait.UnsafeOnCompleted(continuation);
            if (!releaseFirst) gate.Release();
            if (i >= 1_000) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            resumed.Wait(token);
            if (timed) Assert.True(timedWait.GetResult());
            else wait.GetResult();
        }

        Assert.False(ranInline);
        Assert.Equal(0, gate.CurrentCount);
        return allocated;
    }

    /// <summary>取消也必须唤醒已挂起的默认续体，保留取消令牌并允许下一轮重新租用。</summary>
    [Fact(Timeout = 10_000)]
    public async Task CanceledWaiter_WakesConsumerAndPreservesToken()
    {
        using var gate = new AsyncConcurrencyLimiter(1, 0);
        using var canceled = new CancellationTokenSource();
        var pending = gate.WaitAsync(canceled.Token);
        var resumed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Register(pending, resumed.SetResult, flowContext: false);
        await canceled.CancelAsync();
        await resumed.Task.WaitAsync(TestContext.Current.CancellationToken);
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await pending);
        Assert.Equal(canceled.Token, error.CancellationToken);
        var next = gate.WaitAsync(TestContext.Current.CancellationToken);
        gate.Release();
        await next;
        Assert.Equal(0, gate.CurrentCount);
    }

    /// <summary>显式要求流动执行上下文时，续体应看到登记时的值。</summary>
    [Fact(Timeout = 10_000)]
    public async Task SafeRegistration_FlowsExecutionContext()
    {
        using var gate = new AsyncConcurrencyLimiter(1, 0);
        var context = new AsyncLocal<int> { Value = 1 };
        var observed = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = gate.WaitAsync(TestContext.Current.CancellationToken);
        Register(pending, () => observed.TrySetResult(context.Value), flowContext: true);
        context.Value = 2;
        gate.Release();
        Assert.Equal(1, await observed.Task.WaitAsync(TestContext.Current.CancellationToken));
        await pending;
    }

    /// <summary>隔离测试运行器的调度上下文，分别验证安全登记和默认无上下文登记。</summary>
    private static void Register(ValueTask pending, Action callback, bool flowContext)
    {
        var awaiter = pending.ConfigureAwait(false).GetAwaiter();
        if (flowContext) awaiter.OnCompleted(callback);
        else awaiter.UnsafeOnCompleted(callback);
    }

    /// <summary>先挂起全部消费者，再轮流交接唯一许可，验证回调内立即复用节点不会覆盖后继续体。</summary>
    [Fact(Timeout = 15_000)]
    public async Task ConcurrentHandoffs_ResumeEveryWaiterExactlyOnce()
    {
        using var gate = new AsyncConcurrencyLimiter(1, 0);
        var token = TestContext.Current.CancellationToken;
        var workers = new Task[8];
        var completed = 0;
        for (var i = 0; i < workers.Length; i++)
            workers[i] = ConsumeAsync(gate, token);
        gate.Release();
        await Task.WhenAll(workers).WaitAsync(token);
        Assert.Equal(4_000, completed);
        Assert.Equal(1, gate.CurrentCount);

        /// <summary>使用网关发送时的无上下文等待方式，只有当前许可持有者能更新计数。</summary>
        async Task ConsumeAsync(AsyncConcurrencyLimiter limiter, CancellationToken cancellationToken)
        {
            for (var i = 0; i < 500; i++)
            {
                await limiter.WaitAsync(cancellationToken).ConfigureAwait(false);
                completed++;
                limiter.Release();
            }
        }
    }

    /// <summary>带调度上下文的计时等待应交回登记时的自定义调度器。</summary>
    [Fact(Timeout = 10_000)]
    public async Task ScheduledRegistration_UsesOriginalScheduler()
    {
        using var gate = new AsyncConcurrencyLimiter(1, 0);
        var token = TestContext.Current.CancellationToken;
        var scheduler = new ConcurrentExclusiveSchedulerPair(TaskScheduler.Default, 1);
        var observed = new TaskCompletionSource<TaskScheduler>(TaskCreationOptions.RunContinuationsAsynchronously);
        var pending = gate.WaitAsync(30_000, token);
        await Task.Factory.StartNew(() =>
            pending.GetAwaiter().UnsafeOnCompleted(() => observed.TrySetResult(TaskScheduler.Current)),
            token, TaskCreationOptions.None, scheduler.ExclusiveScheduler);
        gate.Release();
        Assert.Same(scheduler.ExclusiveScheduler, await observed.Task.WaitAsync(token));
        Assert.True(await pending);
        scheduler.Complete();
        await scheduler.Completion.WaitAsync(token);
    }
}
