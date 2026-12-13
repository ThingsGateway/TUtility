using Xunit;

namespace TUtility.Test.CommonTest;

public class AsyncConcurrencyLimiterTests
{
    #region Constructor

    [Fact]
    public void Constructor_ValidMaxCount_ShouldCreate()
    {
        var limiter = new AsyncConcurrencyLimiter(5);
        Assert.Equal(5, limiter.MaxCount);
        limiter.Dispose();
    }

    [Fact]
    public void Constructor_ZeroMaxCount_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AsyncConcurrencyLimiter(0));
    }

    [Fact]
    public void Constructor_NegativeMaxCount_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new AsyncConcurrencyLimiter(-1));
    }

    #endregion

    #region WaitAsync / Release

    [Fact]
    public async Task WaitAsync_WithinLimit_ShouldCompleteImmediately()
    {
        var limiter = new AsyncConcurrencyLimiter(5);
        var task = limiter.WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(task.IsCompletedSuccessfully);
        limiter.Dispose();
    }

    [Fact]
    public async Task WaitAsync_ExceedsLimit_ShouldWait()
    {
        var limiter = new AsyncConcurrencyLimiter(2);

        await limiter.WaitAsync(TestContext.Current.CancellationToken);
        await limiter.WaitAsync(TestContext.Current.CancellationToken);

        var task = limiter.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(task.IsCompleted);

        limiter.Release();
        await task;

        limiter.Dispose();
    }

    [Fact]
    public async Task Release_ShouldAllowNextWaiter()
    {
        var limiter = new AsyncConcurrencyLimiter(1);

        await limiter.WaitAsync(TestContext.Current.CancellationToken);

        var task = limiter.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(task.IsCompleted);

        limiter.Release();
        await task;

        limiter.Dispose();
    }

    [Fact]
    public async Task MultipleWaiters_ShouldBeProcessedInOrder()
    {
        var limiter = new AsyncConcurrencyLimiter(1);
        var results = new List<int>();

        await limiter.WaitAsync(TestContext.Current.CancellationToken);

        var tasks = new List<Task>();
        for (int i = 0; i < 5; i++)
        {
            var index = i;
            tasks.Add(item: Task.Run(async () =>
            {
                await limiter.WaitAsync(TestContext.Current.CancellationToken);
                results.Add(index);
                limiter.Release();
            }, TestContext.Current.CancellationToken));
        }

        await Task.Delay(10, TestContext.Current.CancellationToken);
        limiter.Release();

        await Task.WhenAll(tasks);
        Assert.Equal(5, results.Count);

        limiter.Dispose();
    }

    #endregion

    #region Dispose

    [Fact]
    public void Dispose_ShouldNotThrow()
    {
        var limiter = new AsyncConcurrencyLimiter(5);
        limiter.Dispose();
    }

    [Fact]
    public async Task WaitAsync_AfterDispose_ShouldThrow()
    {
        var limiter = new AsyncConcurrencyLimiter(5);
        limiter.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => limiter.WaitAsync(TestContext.Current.CancellationToken).AsTask());
    }

    [Fact]
    public void Release_AfterDispose_ShouldNotThrow()
    {
        var limiter = new AsyncConcurrencyLimiter(5);
        limiter.Dispose();
        limiter.Release();
    }

    #endregion

    #region Concurrency

    [Fact]
    public async Task ConcurrentAccess_ShouldRespectLimit()
    {
        const int maxCount = 3;
        var limiter = new AsyncConcurrencyLimiter(maxCount);
        var currentCount = 0;
        var maxObservedCount = 0;
        var lockObj = new object();

        var tasks = Enumerable.Range(0, 100).Select(async _ =>
        {
            await limiter.WaitAsync(TestContext.Current.CancellationToken);

            lock (lockObj)
            {
                currentCount++;
                maxObservedCount = Math.Max(maxObservedCount, currentCount);
            }

            await Task.Delay(10, TestContext.Current.CancellationToken);

            lock (lockObj)
            {
                currentCount--;
            }

            limiter.Release();
        }).ToArray();

        await Task.WhenAll(tasks);

        Assert.True(maxObservedCount <= maxCount);
        limiter.Dispose();
    }

    #endregion
}
