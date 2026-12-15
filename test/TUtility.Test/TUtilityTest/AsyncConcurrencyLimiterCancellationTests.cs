using System.Runtime.CompilerServices;

using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>验证池化许可的取消、超时、信号和租约回收边界。</summary>
public sealed class AsyncConcurrencyLimiterCancellationTests
{
    /// <summary>已经授予但尚未消费的结果必须保持有效，后续请求只能复用其他已经消费的节点。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GrantedWaiter_DelayedConsumption_PreservesResult(bool timed)
    {
        using var signal = new AsyncConcurrencyLimiter(1, 0);
        var token = TestContext.Current.CancellationToken;
        var deferred = signal.WaitAsync(timed ? 10000 : Timeout.Infinite, token);
        signal.Release();
        Assert.True(deferred.IsCompletedSuccessfully);
        for (var i = 0; i < 256; i++)
        {
            var next = signal.WaitAsync(token);
            Assert.False(next.IsCompleted);
            signal.Release();
            await next;
        }
        Assert.True(await deferred);
        Assert.False(await signal.WaitAsync(0, token));
    }

    /// <summary>超过空闲池上限的突发排队在取消并延迟消费后，不能吞掉下一次信号或污染复用租约。</summary>
    [Fact]
    public async Task CancelledBurst_DelayedConsumption_PreservesNextSignal()
    {
        using var signal = new AsyncConcurrencyLimiter(1, 0);
        using var cancelled = new CancellationTokenSource();
        var waits = new ValueTask<bool>[1152];
        for (var i = 0; i < waits.Length; i++)
            waits[i] = signal.WaitAsync(i % 2 == 0 ? Timeout.Infinite : 10000, cancelled.Token);
        await cancelled.CancelAsync();
        signal.Release();
        for (var i = waits.Length - 1; i >= 0; i--)
        {
            Assert.True(waits[i].IsCanceled);
            try
            {
                await waits[i];
                Assert.Fail("The cancelled wait unexpectedly succeeded.");
            }
            catch (OperationCanceledException exception)
            {
                Assert.Equal(cancelled.Token, exception.CancellationToken);
            }
        }
        Assert.True(await signal.WaitAsync(0, TestContext.Current.CancellationToken));
        Assert.False(await signal.WaitAsync(0, TestContext.Current.CancellationToken));
        for (var i = 0; i < 1152; i++)
        {
            var next = signal.WaitAsync(10000, TestContext.Current.CancellationToken);
            Assert.False(next.IsCompleted);
            signal.Release();
            Assert.True(await next);
        }
        Assert.Equal(0, signal.CurrentCount);
    }

    /// <summary>取消、短超时与释放交错时，信号要么交付当前等待者，要么留给后继，不能丢失或重复。</summary>
    [Fact]
    public async Task CancellationTimeoutReleaseRace_PreservesSignal()
    {
        using var signal = new AsyncConcurrencyLimiter(1, 0);
        for (var i = 0; i < 256; i++)
        {
            using var cancelled = new CancellationTokenSource();
            var waiting = signal.WaitAsync(1, cancelled.Token);
            var release = Task.Run(signal.Release, TestContext.Current.CancellationToken);
            var cancel = Task.Run(cancelled.Cancel, TestContext.Current.CancellationToken);
            var acquired = false;
            try
            {
                acquired = await waiting;
            }
            catch (OperationCanceledException exception)
            {
                Assert.Equal(cancelled.Token, exception.CancellationToken);
            }
            await Task.WhenAll(release, cancel);
            Assert.Equal(acquired ? 0 : 1, signal.CurrentCount);
            Assert.Equal(!acquired, await signal.WaitAsync(0, TestContext.Current.CancellationToken));
            Assert.False(await signal.WaitAsync(0, TestContext.Current.CancellationToken));
        }
    }

    /// <summary>消费取消结果后，空闲节点不能继续保留已经释放的请求取消源。</summary>
    [Fact]
    public async Task ConsumedCancellation_DoesNotRetainTokenSource()
    {
        using var signal = new AsyncConcurrencyLimiter(1, 0);
        var source = await CancelAndConsumeAsync(signal);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Assert.False(source.IsAlive);
        GC.KeepAlive(signal);
    }

    /// <summary>消费后即使没有后续请求复用节点，也必须释放续接委托捕获的载荷。</summary>
    [Fact]
    public async Task ConsumedWaiter_DoesNotRetainContinuationState()
    {
        using var signal = new AsyncConcurrencyLimiter(1, 0);
        var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var payload = RegisterPayloadContinuation(signal, completed);
        signal.Release();
        await completed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        for (var i = 0; i < 10 && payload.IsAlive; i++)
        {
            await Task.Yield();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
        Assert.False(payload.IsAlive);
        Assert.Equal(0, signal.CurrentCount);
        signal.Release();
        Assert.True(await signal.WaitAsync(0, TestContext.Current.CancellationToken));
        GC.KeepAlive(signal);
    }

    /// <summary>在独立栈帧中完成取消与消费，返回仅用于核对请求是否仍被节点保留的弱引用。</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async ValueTask<WeakReference> CancelAndConsumeAsync(AsyncConcurrencyLimiter signal)
    {
        using var source = new CancellationTokenSource();
        var waiting = signal.WaitAsync(source.Token);
        source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await waiting);
        return new WeakReference(source);
    }

    /// <summary>通过公开等待器登记持有载荷的续接，执行完毕后外部只留下弱引用。</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference RegisterPayloadContinuation(AsyncConcurrencyLimiter signal, TaskCompletionSource completed)
    {
        var payload = new byte[1024 * 1024];
        var awaiter = signal.WaitAsync(TestContext.Current.CancellationToken).GetAwaiter();
        awaiter.UnsafeOnCompleted(() =>
        {
            try
            {
                awaiter.GetResult();
                GC.KeepAlive(payload);
                completed.TrySetResult();
            }
            catch (Exception exception)
            {
                completed.TrySetException(exception);
            }
        });
        return new WeakReference(payload);
    }

    /// <summary>固定生命周期令牌与正超时的热路径复用节点，分配预算阻止恢复逐次等待对象。</summary>
    [Fact]
    public async Task RepeatedCancelableWaits_ReuseConsumedNodes()
    {
        using var gate = new AsyncConcurrencyLimiter(1);
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        await WaitRepeatedlyAsync(1000);
        var measurementThread = Environment.CurrentManagedThreadId;
        var before = GC.GetAllocatedBytesForCurrentThread();
        await WaitRepeatedlyAsync(10000);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(measurementThread, Environment.CurrentManagedThreadId);
        Assert.InRange(allocated, 0, 80000);
        Assert.Equal(1, gate.CurrentCount);

        /// <summary>先占满再排队，交付并消费结果后才归还许可，保证每轮都经过等待节点。</summary>
        async ValueTask WaitRepeatedlyAsync(int count)
        {
            for (var index = 0; index < count; index++)
            {
                await gate.WaitAsync(lifetime.Token);
                var waiting = gate.WaitAsync(1000, lifetime.Token);
                gate.Release();
                if (!await waiting) throw new InvalidOperationException("Unexpected timeout.");
                gate.Release();
            }
        }
    }

    /// <summary>取消队列中的请求不能放行其后的请求，也不能改变剩余请求的先进先出顺序。</summary>
    [Fact]
    public async Task CancelledWaiter_DoesNotConsumeOrReleasePermit()
    {
        using var gate = new AsyncConcurrencyLimiter(1);
        using var cancelled = new CancellationTokenSource();
        await gate.WaitAsync(TestContext.Current.CancellationToken);
        var first = gate.WaitAsync(TestContext.Current.CancellationToken);
        var skipped = gate.WaitAsync(cancelled.Token);
        var last = gate.WaitAsync(TestContext.Current.CancellationToken);
        await cancelled.CancelAsync();
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await skipped);
        Assert.Equal(cancelled.Token, error.CancellationToken);
        Assert.False(first.IsCompleted);
        Assert.False(last.IsCompleted);
        gate.Release();
        await first;
        Assert.False(last.IsCompleted);
        gate.Release();
        await last;
        Assert.Equal(0, gate.CurrentCount);
        gate.Release();
        Assert.Equal(1, gate.CurrentCount);
    }

    /// <summary>许可先交付时，随后取消原令牌不能撤回许可或影响下一轮租约。</summary>
    [Fact]
    public async Task GrantedWaiter_IgnoresLateCancellation()
    {
        using var gate = new AsyncConcurrencyLimiter(1);
        using var cancelled = new CancellationTokenSource();
        await gate.WaitAsync(TestContext.Current.CancellationToken);
        var waiting = gate.WaitAsync(cancelled.Token);
        gate.Release();
        await cancelled.CancelAsync();
        await waiting;
        Assert.Equal(0, gate.CurrentCount);
        var next = gate.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(next.IsCompleted);
        gate.Release();
        await next;
        gate.Release();
        Assert.Equal(1, gate.CurrentCount);
    }

    /// <summary>超时移除队首请求，后续正常等待者必须等到实际持有者释放许可。</summary>
    [Fact]
    public async Task Timeout_DoesNotReleaseAnotherWaitersPermit()
    {
        using var gate = new AsyncConcurrencyLimiter(1);
        await gate.WaitAsync(TestContext.Current.CancellationToken);
        var expired = gate.WaitAsync(20, TestContext.Current.CancellationToken).AsTask();
        var next = gate.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(await expired.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.False(next.IsCompleted);
        Assert.Equal(0, gate.CurrentCount);
        gate.Release();
        await next;
        gate.Release();
        Assert.Equal(1, gate.CurrentCount);
    }

    /// <summary>连续短期限等待即使碰到计时粒度边界也必须完成，不能遗漏单次超时唤醒。</summary>
    [Fact]
    public async Task ShortTimeouts_AlwaysCompleteAfterNodeReuse()
    {
        using var signal = new AsyncConcurrencyLimiter(1, 0);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(10));
        for (var i = 0; i < 64; i++)
            Assert.False(await signal.WaitAsync(1, budget.Token));
        signal.Release();
        Assert.True(await signal.WaitAsync(0, budget.Token));
    }

    /// <summary>已归还节点残留的超时回调不能结束复用该节点的无期限等待。</summary>
    [Fact]
    public async Task ReusedWaiter_IgnoresPreviousDeadline()
    {
        using var gate = new AsyncConcurrencyLimiter(1);
        await gate.WaitAsync(TestContext.Current.CancellationToken);
        for (var i = 0; i < 100; i++)
        {
            var timed = gate.WaitAsync(20, TestContext.Current.CancellationToken);
            gate.Release();
            Assert.True(await timed);
            var next = gate.WaitAsync(TestContext.Current.CancellationToken);
            await Task.Delay(30, TestContext.Current.CancellationToken);
            Assert.False(next.IsCompleted);
            gate.Release();
            await next;
        }
        gate.Release();
        Assert.Equal(1, gate.CurrentCount);
    }

    /// <summary>初始无许可的单槽信号合并多次通知，取消的消费者不吞掉后续通知。</summary>
    [Fact]
    public async Task Signal_CoalescesAndSurvivesCancelledConsumer()
    {
        using var signal = new AsyncConcurrencyLimiter(1, 0);
        using var cancelled = new CancellationTokenSource();
        var waiting = signal.WaitAsync(cancelled.Token);
        Assert.False(waiting.IsCompleted);
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await waiting);
        signal.Release();
        signal.Release();
        Assert.Equal(1, signal.CurrentCount);
        await signal.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(await signal.WaitAsync(0, TestContext.Current.CancellationToken));
        var next = signal.WaitAsync(TestContext.Current.CancellationToken);
        signal.Release();
        await next;
        Assert.Equal(0, signal.CurrentCount);
    }

    /// <summary>提前取消不能消耗空闲许可；无限超时与立即尝试遵守相同容量边界。</summary>
    [Fact]
    public async Task AlreadyCancelled_DoesNotTakeAvailablePermit()
    {
        using var gate = new AsyncConcurrencyLimiter(1);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await gate.WaitAsync(cancelled.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await gate.WaitAsync(100, cancelled.Token));
        Assert.Equal(1, gate.CurrentCount);
        Assert.True(await gate.WaitAsync(0, TestContext.Current.CancellationToken));
        var next = gate.WaitAsync(Timeout.Infinite, TestContext.Current.CancellationToken);
        Assert.False(next.IsCompleted);
        gate.Release();
        Assert.True(await next);
        gate.Release();
    }

    /// <summary>退场撤回定时与可取消请求，尚未消费的结果随后也能安全读取。</summary>
    [Fact]
    public async Task Dispose_CancelsAllPendingWaiters()
    {
        var gate = new AsyncConcurrencyLimiter(1, 0);
        var indefinite = gate.WaitAsync(TestContext.Current.CancellationToken);
        var timed = gate.WaitAsync(1000, TestContext.Current.CancellationToken);
        gate.Dispose();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await indefinite);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await timed);
        Assert.Throws<ObjectDisposedException>(() => gate.WaitAsync(TestContext.Current.CancellationToken));
        gate.Release();
    }

    /// <summary>释放与取消同时竞争时，每轮恰有一个许可，回收后可以继续出租同一个节点。</summary>
    [Fact]
    public async Task CancellationReleaseRace_PreservesCapacity()
    {
        using var gate = new AsyncConcurrencyLimiter(1);
        for (var i = 0; i < 1000; i++)
        {
            using var cancelled = new CancellationTokenSource();
            await gate.WaitAsync(TestContext.Current.CancellationToken);
            var waiting = gate.WaitAsync(cancelled.Token).AsTask();
            await Task.WhenAll(Task.Run(gate.Release, TestContext.Current.CancellationToken),
                Task.Run(cancelled.Cancel, TestContext.Current.CancellationToken));
            try { await waiting; gate.Release(); }
            catch (OperationCanceledException) { Assert.True(cancelled.IsCancellationRequested); }
            Assert.Equal(1, gate.CurrentCount);
        }
    }

    /// <summary>多个异步消费者实际交错时仍严格遵守并发上限，全部完成后恢复全部许可。</summary>
    [Fact]
    public async Task ConcurrentReuse_RespectsCapacity()
    {
        using var gate = new AsyncConcurrencyLimiter(3);
        var active = 0;
        var completed = 0;
        var tasks = Enumerable.Range(0, 8).Select(async _ =>
        {
            for (var i = 0; i < 500; i++)
            {
                await gate.WaitAsync(TestContext.Current.CancellationToken);
                Assert.InRange(Interlocked.Increment(ref active), 1, 3);
                await Task.Yield();
                Interlocked.Decrement(ref active);
                Interlocked.Increment(ref completed);
                gate.Release();
            }
        });
        await Task.WhenAll(tasks);
        Assert.Equal(4000, completed);
        Assert.Equal(3, gate.CurrentCount);
    }
}
