using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>通过实际取消传播检查缓存身份与链接的一致性。</summary>
public class LinkedCancellationTokenSourceCacheTests
{
    /// <summary>替换任一输入后，旧输入不再取消新操作，新输入必须跨异步等待传播取消。</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task ChangedInput_ShouldRebindCancellation(int changedIndex)
    {
        using var cache = new LinkedCancellationTokenSourceCache();
        using var first = new CancellationTokenSource();
        using var second = new CancellationTokenSource();
        using var third = new CancellationTokenSource();
        using var replacement = new CancellationTokenSource();
        var inputs = new[] { first.Token, second.Token, third.Token };
        _ = cache.GetLinkedTokenSource(inputs[0], inputs[1], inputs[2]).Token;
        inputs[changedIndex] = replacement.Token;
        var token = cache.GetLinkedTokenSource(inputs[0], inputs[1], inputs[2]).Token;
        new[] { first, second, third }[changedIndex].Cancel();
        Assert.False(token.IsCancellationRequested);
        var waiting = Task.Delay(Timeout.Infinite, token);
        replacement.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
    }

    /// <summary>相同有效输入继续复用，源被取消后创建的链接仍反映已取消的输入。</summary>
    [Fact]
    public void SameInputs_ShouldReuseUntilCanceled()
    {
        using var cache = new LinkedCancellationTokenSourceCache();
        using var input = new CancellationTokenSource();
        var source = cache.GetLinkedTokenSource(input.Token, default);
        Assert.Same(source, cache.GetLinkedTokenSource(input.Token, default));
        input.Cancel();
        var rebuilt = cache.GetLinkedTokenSource(input.Token, default);
        Assert.NotSame(source, rebuilt);
        Assert.True(rebuilt.IsCancellationRequested);
    }

    /// <summary>所有者释放后拒绝重新获取，重复释放不产生新的输入注册。</summary>
    [Fact]
    public void DisposedCache_ShouldRejectNewOperations()
    {
        var cache = new LinkedCancellationTokenSourceCache();
        _ = cache.GetLinkedTokenSource(TestContext.Current.CancellationToken, default);
        cache.Dispose();
        cache.Dispose();
        Assert.Throws<ObjectDisposedException>(() => cache.GetLinkedTokenSource(TestContext.Current.CancellationToken, default));
    }
}
