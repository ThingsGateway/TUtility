using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>通过真实调度验证工作项复用后仍正确消费异步结果、隔离同步前缀和限制重入。</summary>
public sealed class TimerSchedulerWorkItemTests
{
    /// <summary>回调收尾已经开始自动推进时，另一线程重新定时仍必须生效，不能被超长周期覆盖。</summary>
    [Fact(Timeout = 15_000)]
    public async Task SetNext_DuringCompletion_PreservesExternalDeadline()
    {
        var token = TestContext.Current.CancellationToken;
        using var provider = new BlockingTimerTimeProvider();
        using var scheduler = TimerScheduler.Create("TimerRearmCompletion");
        scheduler.TimeProvider = provider;
        var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        using var timer = new TimerX(_ =>
        {
            if (Interlocked.Increment(ref calls) == 1) provider.Arm();
            else second.TrySetResult();
        }, null, 10, int.MaxValue, scheduler.Name);
        try
        {
            await provider.Entered.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
            var rearm = Task.Run(() => timer.SetNext(25), token);
            await Task.WhenAny(provider.ConcurrentRead.Task, Task.Delay(100, token));
            provider.Release();
            await rearm.WaitAsync(TimeSpan.FromSeconds(2), token);
            await second.Task.WaitAsync(TimeSpan.FromSeconds(2), token);
        }
        finally
        {
            provider.Release();
        }
    }

    /// <summary>释放只停止后续调度，已开始的异步回调仍能完成；释放本身不能等待业务门闩。</summary>
    [Fact]
    public async Task Dispose_DoesNotInterruptOrWaitForStartedCallback()
    {
        var token = TestContext.Current.CancellationToken;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        Func<object?, Task> callback = async _ =>
        {
            Interlocked.Increment(ref calls);
            entered.TrySetResult();
            await release.Task.ConfigureAwait(false);
            completed.TrySetResult();
        };
        using var timer = new TimerX(callback, null, 0, 10);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
            timer.Dispose();
            Assert.False(completed.Task.IsCompleted);
            release.TrySetResult();
            await completed.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
            await Task.Delay(50, token);
            Assert.Equal(1, Volatile.Read(ref calls));
        }
        finally
        {
            release.TrySetResult();
            if (entered.Task.IsCompleted) await completed.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
        }
    }

    /// <summary>已经完成的值任务也必须消费结果，失败和取消均不得阻止后续周期。</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task CompletedValueTask_IsConsumedAndTimerContinues(int outcome)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var scheduler = TimerScheduler.Create($"consume-{Guid.NewGuid():N}");
        var source = new TimerResultSource(outcome);
        var repeated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        Func<object?, ValueTask> callback = _ =>
        {
            if (Interlocked.Increment(ref calls) == 1) return source.Task;
            repeated.TrySetResult();
            return ValueTask.CompletedTask;
        };
        using var timer = new TimerX(callback, null, 10, 5, scheduler.Name);
        await source.Consumed.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        await repeated.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
    }

    /// <summary>异步回调在首次等待前阻塞时，同一调度器中的同步定时器仍应按时执行。</summary>
    [Fact]
    public async Task AsyncSynchronousPrefix_DoesNotBlockSchedulerThread()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var scheduler = TimerScheduler.Create($"prefix-{Guid.NewGuid():N}");
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var exited = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sibling = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<object?, ValueTask> callback = _ =>
        {
            entered.TrySetResult(Thread.CurrentThread.IsThreadPoolThread);
            try
            {
                if (!release.Wait(TimeSpan.FromSeconds(5), cancellationToken)) throw new TimeoutException("等待释放同步前缀超时。");
                return ValueTask.CompletedTask;
            }
            finally
            {
                exited.TrySetResult();
            }
        };
        using var blocked = new TimerX(callback, null, 10, 0, scheduler.Name);
        try
        {
            Assert.True(await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken));
            using var other = new TimerX(_ => sibling.TrySetResult(), null, 10, 0, scheduler.Name);
            await sibling.Task.WaitAsync(TimeSpan.FromSeconds(2), cancellationToken);
        }
        finally
        {
            release.Set();
            await exited.Task.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
        }
    }

    /// <summary>回调跨越多个计划周期仍只允许一个在途执行，结束后可以继续触发。</summary>
    [Fact]
    public async Task AsyncCallback_RemainsNonReentrantAcrossAwaits()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var scheduler = TimerScheduler.Create($"non-reentrant-{Guid.NewGuid():N}");
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var active = 0;
        var maximum = 0;
        var calls = 0;
        var sync = new object();
        Func<object?, ValueTask> callback = async _ =>
        {
            var current = Interlocked.Increment(ref active);
            lock (sync) maximum = Math.Max(maximum, current);
            try
            {
                await Task.Delay(15, cancellationToken);
            }
            finally
            {
                Interlocked.Decrement(ref active);
                if (Interlocked.Increment(ref calls) >= 5) completed.TrySetResult();
            }
        };
        using var timer = new TimerX(callback, null, 10, 1, scheduler.Name) { Reentrant = false };
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
        Assert.Equal(1, maximum);
    }
}
