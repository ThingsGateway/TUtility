using TUtility.PooledAwait;

using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>延迟完成源在任务发出前后的取消与异常状态一致。</summary>
public sealed class PooledLazyCompletionTests
{
    /// <summary>是否带结果、是否先获取任务都应保留显式选择的完成方式及令牌。</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task PublicationTimingPreservesCompletion(bool generic, bool publishFirst)
    {
        foreach (bool asFault in new[] { false, true })
        {
            using var token = new CancellationTokenSource();
            var error = new OperationCanceledException(token.Token);
            using var typed = LazyTaskCompletionSource<int>.Create();
            using var plain = LazyTaskCompletionSource.Create();
            Task GetTask() => generic ? typed.Task : plain.Task;
            var task = publishFirst ? GetTask() : null;
            if (generic)
            {
                if (asFault) typed.SetException(error);
                else typed.SetCanceled(token.Token);
            }
            else
            {
                if (asFault) plain.SetException(error);
                else plain.SetCanceled(token.Token);
            }
            task ??= GetTask();
            var caught = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
            Assert.Equal(token.Token, caught.CancellationToken);
            Assert.Equal(asFault, task.IsFaulted);
            Assert.Equal(!asFault, task.IsCanceled);
            if (asFault) Assert.Same(error, caught);
        }
    }
}
