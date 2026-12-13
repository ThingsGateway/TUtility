using System.Diagnostics;
using System.Text.Json;

using TUtility.PooledAwait;

using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>验证池化续接保留请求上下文，交叠请求及重复出租不串用身份，并记录真实挂起的分配与 GC。</summary>
public sealed class PooledExecutionContextTests
{
    /// <summary>两个身份反序完成，连续复用同类状态机后仍各自保留排队和主动让出前的上下文。</summary>
    [Theory]
    [InlineData("ValueTask")]
    [InlineData("ValueTaskT")]
    [InlineData("Task")]
    [InlineData("TaskT")]
    public async Task Continuations_PreserveEachRequestContext(string builder)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(15));
        var ambient = new AsyncLocal<string?>();
        for (var iteration = 0; iteration < 16; iteration++)
        {
            using var firstGate = new AsyncConcurrencyLimiter(1, 0);
            using var secondGate = new AsyncConcurrencyLimiter(1, 0);
            var firstValues = new List<string?>();
            var secondValues = new List<string?>();
            var firstIdentity = $"request-A-{iteration}";
            var secondIdentity = $"request-B-{iteration}";
            ambient.Value = firstIdentity;
            var first = ObserveAsync(builder, firstGate, ambient, firstValues.Add, budget.Token);
            ambient.Value = secondIdentity;
            var second = ObserveAsync(builder, secondGate, ambient, secondValues.Add, budget.Token);
            Assert.False(first.IsCompleted);
            Assert.False(second.IsCompleted);
            ambient.Value = "releaser";
            secondGate.Release();
            await second.WaitAsync(budget.Token);
            firstGate.Release();
            await first.WaitAsync(budget.Token);
            Assert.Equal(new[] { firstIdentity, firstIdentity }, firstValues);
            Assert.Equal(new[] { secondIdentity, secondIdentity }, secondValues);
            Assert.Equal("releaser", ambient.Value);
        }
    }

    /// <summary>调用方显式抑制上下文流动时，不把释放许可者或上一租约的身份带入续接。</summary>
    [Theory]
    [InlineData("ValueTask")]
    [InlineData("ValueTaskT")]
    [InlineData("Task")]
    [InlineData("TaskT")]
    public async Task SuppressedFlow_DoesNotBorrowAnotherRequest(string builder)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(15));
        using var gate = new AsyncConcurrencyLimiter(1, 0);
        var ambient = new AsyncLocal<string?> { Value = "private-request" };
        var values = new List<string?>();
        Task pending;
        using (ExecutionContext.SuppressFlow())
            pending = ObserveAsync(builder, gate, ambient, values.Add, budget.Token);
        Assert.False(pending.IsCompleted);
        ambient.Value = "releaser";
        gate.Release();
        await pending.WaitAsync(budget.Token);
        Assert.Equal(new string?[] { null, null }, values);
        Assert.Equal("releaser", ambient.Value);
    }

    /// <summary>无身份及携带身份的真实异步续接分别采样，防止只测同步完成路径而遗漏捕获成本。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ContinuationFlow_ReportsAllocationAndGc(bool withContext)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(30));
        var ambient = new AsyncLocal<string?>();
        var identity = withContext ? "measurement-request" : null;
        ambient.Value = identity;
        await YieldManyAsync(1024, ambient, identity, budget.Token);
        const int count = 50_000;
        for (var window = 0; window < 3; window++)
        {
            var gen0 = GC.CollectionCount(0);
            var gen1 = GC.CollectionCount(1);
            var gen2 = GC.CollectionCount(2);
            var before = GC.GetTotalAllocatedBytes(true);
            var started = Stopwatch.GetTimestamp();
            var mismatches = await YieldManyAsync(count, ambient, identity, budget.Token);
            var elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            var bytes = GC.GetTotalAllocatedBytes(true) - before;
            TestContext.Current.TestOutputHelper!.WriteLine(JsonSerializer.Serialize(new
            {
                operation = "pooled-continuation-context",
                withContext,
                window,
                count,
                bytes,
                bytesPerResume = bytes / (double)count,
                elapsed,
                mismatches,
                collections = new[] { GC.CollectionCount(0) - gen0, GC.CollectionCount(1) - gen1, GC.CollectionCount(2) - gen2 }
            }));
            Assert.Equal(0, mismatches);
        }
    }

    /// <summary>同一行为覆盖四种公共池化构建器，不依赖内部状态机字段或测试专用生产入口。</summary>
    private static async Task ObserveAsync(string builder, AsyncConcurrencyLimiter gate, AsyncLocal<string?> ambient,
        Action<string?> observe, CancellationToken cancellationToken)
    {
        switch (builder)
        {
            case "ValueTask": await ObserveValueAsync(gate, ambient, observe, cancellationToken); break;
            case "ValueTaskT": await ObserveValueResultAsync(gate, ambient, observe, cancellationToken); break;
            case "Task": await ObserveTaskAsync(gate, ambient, observe, cancellationToken); break;
            case "TaskT": await ObserveTaskResultAsync(gate, ambient, observe, cancellationToken); break;
            default: throw new ArgumentOutOfRangeException(nameof(builder));
        }
    }

    /// <summary>无返回值 ValueTask 构建器在许可等待和线程池让出后读取身份。</summary>
    private static async PooledValueTask ObserveValueAsync(AsyncConcurrencyLimiter gate, AsyncLocal<string?> ambient,
        Action<string?> observe, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        observe(ambient.Value);
        await Task.Yield();
        observe(ambient.Value);
    }

    /// <summary>有返回值 ValueTask 构建器使用相同的两处真实挂起。</summary>
    private static async PooledValueTask<int> ObserveValueResultAsync(AsyncConcurrencyLimiter gate, AsyncLocal<string?> ambient,
        Action<string?> observe, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        observe(ambient.Value);
        await Task.Yield();
        observe(ambient.Value);
        return 0;
    }

    /// <summary>无返回值 Task 构建器使用相同的两处真实挂起。</summary>
    private static async PooledTask ObserveTaskAsync(AsyncConcurrencyLimiter gate, AsyncLocal<string?> ambient,
        Action<string?> observe, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        observe(ambient.Value);
        await Task.Yield();
        observe(ambient.Value);
    }

    /// <summary>有返回值 Task 构建器使用相同的两处真实挂起。</summary>
    private static async PooledTask<int> ObserveTaskResultAsync(AsyncConcurrencyLimiter gate, AsyncLocal<string?> ambient,
        Action<string?> observe, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        observe(ambient.Value);
        await Task.Yield();
        observe(ambient.Value);
        return 0;
    }

    /// <summary>在同一池化方法内连续挂起，测量续接本身并逐次核对身份，不为每次迭代创建 Task。</summary>
    private static async PooledValueTask<int> YieldManyAsync(int count, AsyncLocal<string?> ambient, string? identity,
        CancellationToken cancellationToken)
    {
        var mismatches = 0;
        for (var index = 0; index < count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();
            if (ambient.Value != identity) mismatches++;
        }
        return mismatches;
    }
}
