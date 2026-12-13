using TUtility.PooledAwait;

using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>检查完成句柄的终态竞争、异常传播与取消令牌。</summary>
public class ValueTaskCompletionSourceTests
{
    /// <summary>句柄副本共享终态，并发竞争只能成功一次。</summary>
    [Fact]
    public async Task Copies_ConcurrentCompletion_HaveOneWinner()
    {
        var source = ValueTaskCompletionSource<int>.Create();
        var copy = source;
        var winners = 0;
        Parallel.For(0, 32, value =>
        {
            if (copy.TrySetResult(value)) Interlocked.Increment(ref winners);
        });
        Assert.Equal(1, winners);
        Assert.InRange(await source.Task, 0, 31);
        Assert.Equal(source, copy);
        Assert.False(source.TrySetException(new InvalidOperationException()));
        Assert.False(source.TrySetCanceled(TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() => source.SetResult(99));
    }

    /// <summary>任务保留原始异常，后续完成操作不能覆盖故障。</summary>
    [Fact]
    public async Task Exception_IsPropagatedAndCannotBeOverwritten()
    {
        var source = ValueTaskCompletionSource<int>.Create();
        var error = new InvalidOperationException("completion failed");
        source.SetException(error);
        Assert.Same(error, await Assert.ThrowsAsync<InvalidOperationException>(() => source.Task));
        Assert.False(source.TrySetResult(1));
    }

    /// <summary>取消任务带回调用方令牌，默认句柄拒绝完成。</summary>
    [Fact]
    public async Task Cancellation_PreservesTokenAndDefaultRejectsCompletion()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var source = ValueTaskCompletionSource<int>.Create();
        source.SetCanceled(cancellation.Token);
        var error = await Assert.ThrowsAsync<TaskCanceledException>(() => source.Task);
        Assert.Equal(cancellation.Token, error.CancellationToken);
        var empty = default(ValueTaskCompletionSource<int>);
        Assert.True(empty.IsNull);
        Assert.False(empty.TrySetResult(1));
        Assert.False(empty.TrySetCanceled(TestContext.Current.CancellationToken));
        Assert.False(empty.TrySetException(new InvalidOperationException()));
    }
}
