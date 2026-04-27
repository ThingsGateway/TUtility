using Xunit;

namespace TUtility.Test.CommonTest;

public class AsyncAutoResetEventTests
{
    #region WaitOneAsync / Set

    [Fact]
    public async Task WaitOneAsync_AfterSet_ShouldComplete()
    {
        var evt = new AsyncAutoResetEvent();
        evt.Set();
        await evt.WaitOneAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task WaitOneAsync_BeforeSet_ShouldWaitThenComplete()
    {
        var evt = new AsyncAutoResetEvent();
        var task = evt.WaitOneAsync(TestContext.Current.CancellationToken);

        Assert.False(task.IsCompleted);

        evt.Set();

        await task;
    }

    [Fact]
    public async Task Set_MultipleWaiters_ShouldReleaseSingleWaiter()
    {
        var evt = new AsyncAutoResetEvent();
        var task1 = evt.WaitOneAsync(TestContext.Current.CancellationToken);
        var task2 = evt.WaitOneAsync(TestContext.Current.CancellationToken);

        evt.Set();
        await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.True(task1.IsCompleted || task2.IsCompleted);
        Assert.False(task1.IsCompleted && task2.IsCompleted);

        evt.Set();
        await Task.WhenAll(task1, task2);
    }

    [Fact]
    public async Task Set_WithoutWaiter_ShouldBeConsumedByNextWait()
    {
        var evt = new AsyncAutoResetEvent();
        evt.Set();

        var task = evt.WaitOneAsync(TestContext.Current.CancellationToken);
        await task;
        Assert.True(task.IsCompleted);
    }

    [Fact]
    public async Task Set_MultipleTimesWithoutWaiter_ShouldStoreSingleSignal()
    {
        var evt = new AsyncAutoResetEvent();
        evt.Set();
        evt.Set();
        evt.Set();

        await evt.WaitOneAsync(TestContext.Current.CancellationToken);

        var result = await evt.WaitOneAsync(TimeSpan.FromMilliseconds(50));
        Assert.False(result);
    }

    #endregion

    #region WaitOneAsync with CancellationToken

    [Fact]
    public async Task WaitOneAsync_WithCancellation_ShouldThrowOnCancel()
    {
        var evt = new AsyncAutoResetEvent();
        var cts = new CancellationTokenSource(50);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => evt.WaitOneAsync(cts.Token));
    }

    [Fact]
    public async Task WaitOneAsync_AlreadyCanceled_ShouldThrowImmediately()
    {
        var evt = new AsyncAutoResetEvent();
        var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => evt.WaitOneAsync(cts.Token));
    }

    [Fact]
    public async Task WaitOneAsync_CancelBeforeSignal_ShouldRemoveFromQueue()
    {
        var evt = new AsyncAutoResetEvent();
        var cts = new CancellationTokenSource();

        var task = evt.WaitOneAsync(cts.Token);
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }

    #endregion

    #region WaitOneAsync with Timeout

    [Fact]
    public async Task WaitOneAsync_WithTimeout_ShouldReturnFalseOnExpiry()
    {
        var evt = new AsyncAutoResetEvent();
        var result = await evt.WaitOneAsync(TimeSpan.FromMilliseconds(50));
        Assert.False(result);
    }

    [Fact]
    public async Task WaitOneAsync_WithTimeout_ShouldReturnTrueWhenSignaled()
    {
        var evt = new AsyncAutoResetEvent();
        _ = Task.Run(async () =>
        {
            await Task.Delay(10);
            evt.Set();
        }, TestContext.Current.CancellationToken);
        var result = await evt.WaitOneAsync(TimeSpan.FromMilliseconds(5000));
        Assert.True(result);
    }

    [Fact]
    public async Task WaitOneAsync_WithTimeoutInMs_ShouldWork()
    {
        var evt = new AsyncAutoResetEvent();
        await evt.WaitOneAsync(50);
    }

    [Fact]
    public async Task WaitOneAsync_WithTimeoutInMs_Signaled_ShouldReturnTrue()
    {
        var evt = new AsyncAutoResetEvent();
        _ = Task.Run(async () =>
        {
            await Task.Delay(10);
            evt.Set();
        }, TestContext.Current.CancellationToken);
        await evt.WaitOneAsync(5000);
    }

    #endregion

    #region Auto-Reset Behavior

    [Fact]
    public async Task AutoReset_ShouldNotStaySignaled()
    {
        var evt = new AsyncAutoResetEvent();
        evt.Set();

        await evt.WaitOneAsync(TestContext.Current.CancellationToken);

        var result = await evt.WaitOneAsync(TimeSpan.FromMilliseconds(50));
        Assert.False(result);
    }

    [Fact]
    public async Task AutoReset_AfterWait_ShouldResetSignal()
    {
        var evt = new AsyncAutoResetEvent();
        evt.Set();
        await evt.WaitOneAsync(TestContext.Current.CancellationToken);

        evt.Set();
        await evt.WaitOneAsync(TestContext.Current.CancellationToken);

        var result = await evt.WaitOneAsync(TimeSpan.FromMilliseconds(50));
        Assert.False(result);
    }

    #endregion

    #region SetAll

    [Fact]
    public async Task SetAll_ShouldReleaseAllWaiters()
    {
        var evt = new AsyncAutoResetEvent();
        var task1 = evt.WaitOneAsync(TestContext.Current.CancellationToken);
        var task2 = evt.WaitOneAsync(TestContext.Current.CancellationToken);
        var task3 = evt.WaitOneAsync(TestContext.Current.CancellationToken);

        Assert.False(task1.IsCompleted);
        Assert.False(task2.IsCompleted);
        Assert.False(task3.IsCompleted);

        evt.SetAll();

        await Task.WhenAll(task1, task2, task3);

        Assert.True(task1.IsCompleted);
        Assert.True(task2.IsCompleted);
        Assert.True(task3.IsCompleted);
    }

    [Fact]
    public async Task SetAll_NoWaiters_ShouldNotThrow()
    {
        var evt = new AsyncAutoResetEvent();
        var exception = Record.Exception(() => evt.SetAll());
        Assert.Null(exception);
    }

    [Fact]
    public async Task SetAll_AfterSetAll_ShouldWorkAgain()
    {
        var evt = new AsyncAutoResetEvent();
        var task1 = evt.WaitOneAsync(TestContext.Current.CancellationToken);
        evt.SetAll();
        await task1;

        var task2 = evt.WaitOneAsync(TestContext.Current.CancellationToken);
        var task3 = evt.WaitOneAsync(TestContext.Current.CancellationToken);

        evt.SetAll();
        await Task.WhenAll(task2, task3);
    }

    [Fact]
    public async Task SetAll_ThenWait_ShouldNotCompleteImmediately()
    {
        var evt = new AsyncAutoResetEvent();
        var task1 = evt.WaitOneAsync(TestContext.Current.CancellationToken);
        evt.SetAll();
        await task1;

        var task2 = evt.WaitOneAsync(TestContext.Current.CancellationToken);
        var result = await Task.WhenAny(task2, Task.Delay(50,TestContext.Current.CancellationToken));
        Assert.NotSame(task2, result);
    }

    #endregion

    #region Constructor

    [Fact]
    public void Constructor_Default_ShouldCreateEvent()
    {
        var evt = new AsyncAutoResetEvent();
        Assert.NotNull(evt);
    }

    [Fact]
    public void Constructor_WithAllowInlining_ShouldCreateEvent()
    {
        var evt = new AsyncAutoResetEvent(allowInliningAwaiters: true);
        Assert.NotNull(evt);
    }

    [Fact]
    public async Task Constructor_WithAllowInliningTrue_ShouldWork()
    {
        var evt = new AsyncAutoResetEvent(allowInliningAwaiters: true);
        evt.Set();
        await evt.WaitOneAsync(TestContext.Current.CancellationToken);
    }

    #endregion

    #region Concurrent Access

    [Fact]
    public async Task ConcurrentSetAndWait_ShouldWork()
    {
        var evt = new AsyncAutoResetEvent();
        var tasks = new List<Task>();
        var counter = 0;

        for (int i = 0; i < 10; i++)
        {
            tasks.Add(Task.Run(async () =>
            {
                await evt.WaitOneAsync(TestContext.Current.CancellationToken);
                Interlocked.Increment(ref counter);
            }, TestContext.Current.CancellationToken));
        }

        for (int i = 0; i < 10; i++)
        {
            evt.Set();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await Task.WhenAll(tasks);
        Assert.Equal(10, counter);
    }

    [Fact]
    public async Task MultipleSignals_ShouldWakeMultipleWaiters()
    {
        var evt = new AsyncAutoResetEvent();
        var completed = 0;

        var waiters = Enumerable.Range(0, 5)
            .Select(_ => Task.Run(async () =>
            {
                await evt.WaitOneAsync(TestContext.Current.CancellationToken);
                Interlocked.Increment(ref completed);
            }, TestContext.Current.CancellationToken    ))
            .ToArray();

        for (int i = 0; i < 5; i++)
        {
            evt.Set();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await Task.WhenAll(waiters);
        Assert.Equal(5, completed);
    }

    #endregion
}
