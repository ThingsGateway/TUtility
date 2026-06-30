using Xunit;

namespace TUtility.Test.CommonTest;

public class ParallelExtensionsTests
{
    #region ParallelForEach (Action<T>)

    [Fact]
    public void ParallelForEach_ShouldProcessAllItems()
    {
        var source = Enumerable.Range(1, 100).ToList();
        var processed = new System.Collections.Concurrent.ConcurrentBag<int>();

        source.ParallelForEach(item => processed.Add(item));

        Assert.Equal(100, processed.Count);
        Assert.All(source, item => Assert.Contains(item, processed));
    }

    [Fact]
    public void ParallelForEach_EmptySource_ShouldNotThrow()
    {
        var source = new List<int>();
        source.ParallelForEach(_ => { });
    }

    #endregion

    #region ParallelForEach (Action<T, ParallelLoopState, long>)

    [Fact]
    public void ParallelForEach_WithStateAndIndex_ShouldProcessAllItems()
    {
        var source = Enumerable.Range(1, 50).ToList();
        var processed = new System.Collections.Concurrent.ConcurrentBag<int>();

        source.ParallelForEach((item, state, index) => processed.Add(item));

        Assert.Equal(50, processed.Count);
    }

    #endregion

    #region ParallelForEach with parallelCount

    [Fact]
    public void ParallelForEach_WithParallelCount_ShouldProcessAllItems()
    {
        var source = Enumerable.Range(1, 100).ToList();
        var processed = new System.Collections.Concurrent.ConcurrentBag<int>();

        source.ParallelForEach(item => processed.Add(item), 2);

        Assert.Equal(100, processed.Count);
    }

    [Fact]
    public void ParallelForEach_ZeroParallelCount_ShouldUseOne()
    {
        var source = Enumerable.Range(1, 10).ToList();
        var processed = new System.Collections.Concurrent.ConcurrentBag<int>();

        source.ParallelForEach(item => processed.Add(item), 0);

        Assert.Equal(10, processed.Count);
    }

    #endregion

    #region ParallelForEachStreamed

    [Fact]
    public void ParallelForEachStreamed_ShouldProcessAllItems()
    {
        var source = Enumerable.Range(1, 100).ToList();
        var processed = new System.Collections.Concurrent.ConcurrentBag<int>();

        source.ParallelForEachStreamed(item => processed.Add(item));

        Assert.Equal(100, processed.Count);
    }

    [Fact]
    public void ParallelForEachStreamed_WithStateAndIndex_ShouldProcessAllItems()
    {
        var source = Enumerable.Range(1, 50).ToList();
        var processed = new System.Collections.Concurrent.ConcurrentBag<int>();

        source.ParallelForEachStreamed((item, state, index) => processed.Add(item));

        Assert.Equal(50, processed.Count);
    }

    [Fact]
    public void ParallelForEachStreamed_WithParallelCount_ShouldProcessAllItems()
    {
        var source = Enumerable.Range(1, 100).ToList();
        var processed = new System.Collections.Concurrent.ConcurrentBag<int>();

        source.ParallelForEachStreamed(item => processed.Add(item), 2);

        Assert.Equal(100, processed.Count);
    }

    [Fact]
    public void ParallelForEachStreamed_ZeroParallelCount_ShouldUseOne()
    {
        var source = Enumerable.Range(1, 10).ToList();
        var processed = new System.Collections.Concurrent.ConcurrentBag<int>();

        source.ParallelForEachStreamed(item => processed.Add(item), 0);

        Assert.Equal(10, processed.Count);
    }

    #endregion

    #region ParallelForEachAsync

    [Fact]
    public async Task ParallelForEachAsync_ShouldProcessAllItems()
    {
        var source = Enumerable.Range(1, 50).ToList();
        var processed = new System.Collections.Concurrent.ConcurrentBag<int>();

        await source.ParallelForEachAsync(async (item, ct) =>
        {
            await Task.Yield();
            processed.Add(item);
        }, 4, cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(50, processed.Count);
        Assert.All(source, item => Assert.Contains(item, processed));
    }

    [Fact]
    public async Task ParallelForEachAsync_WithCancellation_ShouldRespectToken()
    {
        var source = Enumerable.Range(1, 1000).ToList();
        var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            source.ParallelForEachAsync(async (item, ct) =>
            {
                ct.ThrowIfCancellationRequested();
                await Task.Yield();
            }, 4, cts.Token));
    }

    #endregion
}
