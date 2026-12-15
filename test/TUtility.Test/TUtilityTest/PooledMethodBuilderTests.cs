using System.Runtime.CompilerServices;

using TUtility.PooledAwait;

using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>验证池化方法在启动、注册续接及注册方抛错时的可观察行为。</summary>
public sealed class PooledMethodBuilderTests
{
    /// <summary>同一类型的请求成批挂起时，各有独立续接，下一批可以复用整批委托。</summary>
    [Fact]
    public async Task SuspendedBatches_ReuseAllContinuationsAfterWarmup()
    {
        const int width = 512;
        var callbacks = new Action[width];
        var pending = new Task<int>[width];
        var warmed = new HashSet<Action>(ReferenceEqualityComparer.Instance);
        for (int round = 0; round < 2; round++)
        {
            for (int i = 0; i < width; i++)
            {
                var index = i;
                pending[i] = StartSuspended("UnsafeOnCompleted", callback => callbacks[index] = callback,
                    static () => { }, Task.CompletedTask);
            }

            var current = new HashSet<Action>(callbacks, ReferenceEqualityComparer.Instance);
            Assert.Equal(width, current.Count);
            for (int i = width - 1; i >= 0; i--)
            {
                callbacks[i]();
                Assert.True(pending[i].IsCompleted);
                Assert.Equal(42, await pending[i]);
            }

            if (round == 0) warmed = current;
            else Assert.Equal(width, current.Count(warmed.Contains));
        }
    }

    /// <summary>登记已结束的续接立即再次挂起时，第二个挂起点能接手刚释放的盒子。</summary>
    [Fact]
    public async Task Resuspension_ReusesContinuationBeforeMoveNextReturns()
    {
        Action? first = null, second = null;
        var pending = SuspendTwiceAsync(callback => first = callback, callback => second = callback);
        Assert.NotNull(first);
        first();
        Assert.NotNull(second);
        second();
        Assert.Equal(42, await pending);
        Assert.Same(first, second);
    }

    /// <summary>同一状态机依次走普通和关键通知入口，可分别核对两个挂起点的委托身份。</summary>
    private static async PooledValueTask<int> SuspendTwiceAsync(Action<Action> first, Action<Action> second)
    {
        await new SafeAwaiter(first);
        await new CriticalAwaiter(second);
        return 42;
    }

    /// <summary>已发布的任务保留原取消异常，并将消费者的续接移出正在完成任务的回调栈。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PublishedCancellationPreservesExceptionAndDispatch(bool generic)
    {
        using var cancellation = new CancellationTokenSource();
        var error = new OperationCanceledException(cancellation.Token);
        Action? resume = null;
        using var operation = new PooledAwaitOperation("Critical", callback => resume = callback, () => throw error);
        Task published = operation.Start(generic ? "TaskT" : "Task");
        Assert.False(published.IsCompleted);
        Assert.True(published.CreationOptions.HasFlag(TaskCreationOptions.RunContinuationsAsynchronously));
        int completingThread = 0;
        var observed = published.ContinueWith(_ => Environment.CurrentManagedThreadId == Volatile.Read(ref completingThread),
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        Assert.NotNull(resume);
        Volatile.Write(ref completingThread, Environment.CurrentManagedThreadId);
        try { resume(); }
        finally { Volatile.Write(ref completingThread, 0); }
        Assert.False(await observed.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.True(published.IsCanceled);
        var first = await Assert.ThrowsAsync<OperationCanceledException>(() => published);
        var second = await Assert.ThrowsAsync<OperationCanceledException>(() => published);
        Assert.Same(error, first);
        Assert.Same(first, second);
        Assert.Equal(cancellation.Token, first.CancellationToken);
    }

    /// <summary>同步返回字符串时分别保留空引用、空串以及普通字符串的实例。</summary>
    [Theory]
    [InlineData("method")]
    [InlineData("lazy")]
    [InlineData("constant")]
    public async Task SynchronousResultPreservesRepresentation(string source)
    {
        Assert.Null(await ReadCachedResult<string?>(source, null));
        Assert.Same(string.Empty, await ReadCachedResult(source, string.Empty));
        var reference = new string('x', 2);
        Assert.Same(reference, await ReadCachedResult(source, reference));
    }

    /// <summary>即使零值在算术比较中相等，符号和十进制小数位数仍随结果返回。</summary>
    [Theory]
    [InlineData("method")]
    [InlineData("lazy")]
    [InlineData("constant")]
    public async Task SynchronousResultPreservesNumericBits(string source)
    {
        Assert.Equal(int.MinValue, BitConverter.SingleToInt32Bits(await ReadCachedResult(source, -0f)));
        Assert.Equal(long.MinValue, BitConverter.DoubleToInt64Bits(await ReadCachedResult(source, -0d)));
        var scaledZero = new decimal(0, 0, 0, true, 4);
        Assert.Equal(decimal.GetBits(scaledZero), decimal.GetBits(await ReadCachedResult(source, scaledZero)));
    }

    /// <summary>经三种公开入口读取同步结果，延迟源先完成再读取任务。</summary>
    private static Task<T> ReadCachedResult<T>(string source, T value)
    {
        if (source == "method") return SynchronousResult(value).AsTask();
        if (source == "constant") return LazyTaskCompletionSource<T>.CreateConstant(value).Task;
        using var pending = LazyTaskCompletionSource<T>.Create();
        pending.SetResult(value);
        return pending.Task;
    }

    /// <summary>在已完成等待之后把参数直接交给池化构建器。</summary>
    private static async PooledTask<T> SynchronousResult<T>(T value)
    {
        await Task.CompletedTask;
        return value;
    }

    /// <summary>每种返回类型均在首次挂起时恢复调用方的身份，续接仍可读取方法内的身份。</summary>
    [Theory]
    [InlineData("Task")]
    [InlineData("TaskT")]
    [InlineData("ValueTask")]
    [InlineData("ValueTaskT")]
    [InlineData("FireAndForget")]
    public async Task Start_IsolatesCallerContext(string builder)
    {
        var ambient = new AsyncLocal<string?> { Value = "caller" };
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var observed = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Func<Task> start = () =>
        {
            ambient.Value = "callee";
            return gate.Task;
        };
        Action resume = () => observed.SetResult(ambient.Value);

        Task returned = builder switch
        {
            "Task" => StartTask(start, resume).AsTask(),
            "TaskT" => StartTaskResult(start, resume).AsTask(),
            "ValueTask" => StartValueTask(start, resume).AsValueTask().AsTask(),
            "ValueTaskT" => StartValueTaskResult(start, resume).AsValueTask().AsTask(),
            "FireAndForget" => StartFireAndForget(start, resume),
            _ => throw new ArgumentOutOfRangeException(nameof(builder))
        };
        var callerAfterStart = ambient.Value;
        gate.SetResult();
        var identity = await observed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await returned.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Equal("caller", callerAfterStart);
        Assert.Equal("callee", identity);
    }

    /// <summary>注册先失败时，已保存的回调不能执行业务代码，也不能提前恢复后续调用。</summary>
    [Theory]
    [InlineData("OnCompleted")]
    [InlineData("UnsafeOnCompleted")]
    [InlineData("Yield")]
    public async Task RegistrationFailure_IgnoresLateCallback(string path)
    {
        var failure = new InvalidOperationException();
        var resumed = new List<string>();
        Action? late = null;
        var failed = StartSuspended(path, callback => { late = callback; throw failure; },
            () => resumed.Add("failed"), Task.CompletedTask);
        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => failed));

        Action? nextCallback = null;
        var next = StartSuspended(path, callback => nextCallback = callback,
            () => resumed.Add("next"), Task.CompletedTask);
        Assert.NotNull(late);
        late();
        Assert.Empty(resumed);
        Assert.False(next.IsCompleted);
        Assert.NotNull(nextCallback);
        nextCallback();
        Assert.Equal(42, await next.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.Equal(new[] { "next" }, resumed);
    }

    /// <summary>续接先执行并再次挂起时，登记者随后抛错不能完成该任务或使另一调用的续接失效。</summary>
    [Theory]
    [InlineData("OnCompleted")]
    [InlineData("UnsafeOnCompleted")]
    [InlineData("Yield")]
    public async Task RegistrationFailure_AfterResumePreservesBothOperations(string path)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resumed = new List<string>();
        Task<int>? next = null;
        Action? nextCallback = null;
        var first = StartSuspended(path, callback =>
        {
            callback();
            next = StartSuspended(path, pending => nextCallback = pending,
                () => resumed.Add("next"), Task.CompletedTask);
            throw new InvalidOperationException();
        }, () => resumed.Add("first"), gate.Task);

        Assert.False(first.IsCompleted);
        Assert.NotNull(next);
        Assert.False(next.IsCompleted);
        Assert.Equal(new[] { "first" }, resumed);
        Assert.NotNull(nextCallback);
        nextCallback();
        gate.SetResult();
        Assert.Equal(42, await next.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.Equal(42, await first.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        Assert.Equal(new[] { "first", "next" }, resumed);
    }

    /// <summary>另一线程仍在执行续接时注册方抛错，由已启动的续接完成任务。</summary>
    /// <remarks>独立线程执行续接，使登记方的同步屏障不依赖线程池何时补充工作线程。</remarks>
    [Fact]
    public async Task RegistrationFailure_DuringConcurrentResumeKeepsResult()
    {
        using var entered = new ManualResetEventSlim();
        using var finish = new ManualResetEventSlim();
        var token = TestContext.Current.CancellationToken;
        var timeout = TimeSpan.FromSeconds(10);
        Task? dispatch = null;
        var first = StartSuspended("UnsafeOnCompleted", callback =>
        {
            dispatch = Task.Factory.StartNew(callback, token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            if (!entered.Wait(timeout, token)) throw new TimeoutException();
            throw new InvalidOperationException();
        }, () =>
        {
            entered.Set();
            if (!finish.Wait(timeout, token)) throw new TimeoutException();
        }, Task.CompletedTask);

        bool completedDuringResume = first.IsCompleted;
        finish.Set();
        Assert.NotNull(dispatch);
        await dispatch.WaitAsync(timeout, token);
        Assert.False(completedDuringResume);
        Assert.Equal(42, await first.WaitAsync(timeout, token));
    }

    /// <summary>直接调用池化方法，使测试可以在同步启动返回时观察调用者上下文。</summary>
    private static async PooledTask StartTask(Func<Task> start, Action resume)
    {
        await start().ConfigureAwait(false);
        resume();
    }

    /// <summary>通过带结果的 Task 构建器观察相同挂起点。</summary>
    private static async PooledTask<int> StartTaskResult(Func<Task> start, Action resume)
    {
        await start().ConfigureAwait(false);
        resume();
        return 1;
    }

    /// <summary>通过无结果的 ValueTask 构建器观察相同挂起点。</summary>
    private static async PooledValueTask StartValueTask(Func<Task> start, Action resume)
    {
        await start().ConfigureAwait(false);
        resume();
    }

    /// <summary>通过带结果的 ValueTask 构建器观察相同挂起点。</summary>
    private static async PooledValueTask<int> StartValueTaskResult(Func<Task> start, Action resume)
    {
        await start().ConfigureAwait(false);
        resume();
        return 1;
    }

    /// <summary>通过后台构建器启动，完成信号由恢复后的业务回调发出。</summary>
    private static async FireAndForget StartFireAndForget(Func<Task> start, Action resume)
    {
        await start().ConfigureAwait(false);
        resume();
    }

    /// <summary>让主动让出也经过可控的登记回调，启动结束后立即恢复测试宿主的同步上下文。</summary>
    private static Task<int> StartSuspended(string path, Action<Action> register, Action resume, Task gate)
    {
        if (path != "Yield") return SuspendAsync(path, register, resume, gate).AsTask();
        var previous = SynchronizationContext.Current;
        try
        {
            SynchronizationContext.SetSynchronizationContext(new RegistrationContext(register));
            return SuspendAsync(path, register, resume, gate).AsTask();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    /// <summary>先经过指定的登记入口，再由独立任务控制方法最终完成的时间。</summary>
    private static async PooledTask<int> SuspendAsync(string path, Action<Action> register, Action resume, Task gate)
    {
        switch (path)
        {
            case "OnCompleted": await new SafeAwaiter(register); break;
            case "UnsafeOnCompleted": await new CriticalAwaiter(register); break;
            case "Yield": await Task.Yield(); break;
            default: throw new ArgumentOutOfRangeException(nameof(path));
        }
        resume();
        await gate.ConfigureAwait(false);
        return 42;
    }

    /// <summary>通过普通通知接口交付一个必须挂起的等待点。</summary>
    private readonly struct SafeAwaiter(Action<Action> register) : INotifyCompletion
    {
        /// <summary>使编译器进入登记路径。</summary>
        public bool IsCompleted => false;
        /// <summary>保留调用方的登记行为。</summary>
        public SafeAwaiter GetAwaiter() => this;
        /// <summary>恢复后继续执行业务代码。</summary>
        public void GetResult() { }
        /// <summary>由用例决定回调和异常的先后。</summary>
        public void OnCompleted(Action continuation) => register(continuation);
    }

    /// <summary>通过关键通知接口交付相同的等待点。</summary>
    private readonly struct CriticalAwaiter(Action<Action> register) : ICriticalNotifyCompletion
    {
        /// <summary>强制经过关键通知入口。</summary>
        public bool IsCompleted => false;
        /// <summary>保留调用方的登记行为。</summary>
        public CriticalAwaiter GetAwaiter() => this;
        /// <summary>正常取得空结果。</summary>
        public void GetResult() { }
        /// <summary>普通登记也使用同一交付操作。</summary>
        public void OnCompleted(Action continuation) => register(continuation);
        /// <summary>控制关键通知入口收到的续接。</summary>
        public void UnsafeOnCompleted(Action continuation) => register(continuation);
    }

    /// <summary>将 Task.Yield 投递的回调和参数交给用例统一驱动。</summary>
    private sealed class RegistrationContext(Action<Action> register) : SynchronizationContext
    {
        /// <summary>保留投递参数，使同步或延迟调用均执行原续接。</summary>
        public override void Post(SendOrPostCallback callback, object? state) => register(() => callback(state));
    }
}
