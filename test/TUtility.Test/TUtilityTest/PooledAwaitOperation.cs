using System.Runtime.CompilerServices;

using TUtility.PooledAwait;

namespace TUtility.Test.CommonTest;

/// <summary>让五种池化返回类型在自身状态机中经过同一受控挂起点，向测试暴露实际任务或后台完成通知。</summary>
internal sealed class PooledAwaitOperation(string path, Action<Action> register, Func<int> finish) : IDisposable
{
    /// <summary>首次恢复时记录调用次数或等待并发屏障。</summary>
    internal Action? Resumed { get; init; }
    /// <summary>控制首次恢复后是否再次挂起。</summary>
    internal Task Tail { get; init; } = Task.CompletedTask;
    /// <summary>仅接收本次后台调用预期产生的异常。</summary>
    internal Exception? ExpectedError { get; init; }
    /// <summary>后台方法没有表示最终结果的任务，测试用此信号等待业务结束或异常事件。</summary>
    private TaskCompletionSource<int>? _background;

    /// <summary>直接返回池化入口产生的任务，避免异步测试包装改变故障或取消状态。</summary>
    internal Task Start(string builder)
    {
        var original = SynchronizationContext.Current;
        if (path == "Post") SynchronizationContext.SetSynchronizationContext(new PostingContext(register));
        try
        {
            return builder switch
            {
                "Task" => RunTask().AsTask(),
                "TaskT" => RunTaskResult().AsTask(),
                "ValueTask" => RunValue().AsValueTask().AsTask(),
                "ValueTaskT" => RunValueResult().AsValueTask().AsTask(),
                "FireAndForget" => StartBackground(),
                _ => throw new ArgumentOutOfRangeException(nameof(builder))
            };
        }
        finally
        {
            if (path == "Post") SynchronizationContext.SetSynchronizationContext(original);
        }
    }

    /// <summary>后台调用通过原有异常事件或其业务返回值发出探测信号。</summary>
    private Task StartBackground()
    {
        _background = new(TaskCreationOptions.RunContinuationsAsynchronously);
        if (ExpectedError != null) FireAndForget.Exception += OnBackgroundError;
        _ = RunBackground();
        return _background.Task;
    }

    /// <summary>按异常对象的身份识别本次后台调用，保留原始异常供用例检查。</summary>
    private void OnBackgroundError(Exception error)
    {
        if (ReferenceEquals(error, ExpectedError) || ReferenceEquals(error.InnerException, ExpectedError))
            _background!.TrySetException(error);
    }

    /// <summary>解除当前后台调用的事件订阅。</summary>
    public void Dispose()
    {
        if (_background != null && ExpectedError != null) FireAndForget.Exception -= OnBackgroundError;
    }

    /// <summary>在无结果的任务内登记、恢复并执行最终业务操作。</summary>
    private async PooledTask RunTask()
    {
        if (path == "Safe") await new SafeAwaiter(register);
        else if (path == "Post" || path == "Yield") await Task.Yield();
        else await new CriticalAwaiter(register, path == "Completed");
        Resumed?.Invoke();
        await Tail.ConfigureAwait(false);
        finish();
    }

    /// <summary>在带结果的任务内执行相同挂起序列，并返回业务值。</summary>
    private async PooledTask<int> RunTaskResult()
    {
        if (path == "Safe") await new SafeAwaiter(register);
        else if (path == "Post" || path == "Yield") await Task.Yield();
        else await new CriticalAwaiter(register, path == "Completed");
        Resumed?.Invoke();
        await Tail.ConfigureAwait(false);
        return finish();
    }

    /// <summary>在无结果的值任务内直接覆盖两个登记入口和主动让出。</summary>
    private async PooledValueTask RunValue()
    {
        if (path == "Safe") await new SafeAwaiter(register);
        else if (path == "Post" || path == "Yield") await Task.Yield();
        else await new CriticalAwaiter(register, path == "Completed");
        Resumed?.Invoke();
        await Tail.ConfigureAwait(false);
        finish();
    }

    /// <summary>在带结果的值任务内执行相同挂起序列，并返回业务值。</summary>
    private async PooledValueTask<int> RunValueResult()
    {
        if (path == "Safe") await new SafeAwaiter(register);
        else if (path == "Post" || path == "Yield") await Task.Yield();
        else await new CriticalAwaiter(register, path == "Completed");
        Resumed?.Invoke();
        await Tail.ConfigureAwait(false);
        return finish();
    }

    /// <summary>在后台方法真正执行业务后发布成功信号，失败由构建器上报。</summary>
    private async FireAndForget RunBackground()
    {
        if (path == "Safe") await new SafeAwaiter(register);
        else if (path == "Post" || path == "Yield") await Task.Yield();
        else await new CriticalAwaiter(register, path == "Completed");
        Resumed?.Invoke();
        await Tail.ConfigureAwait(false);
        _background!.SetResult(finish());
    }

    /// <summary>只提供普通通知接口，使编译器选择 AwaitOnCompleted。</summary>
    private readonly struct SafeAwaiter(Action<Action> register) : INotifyCompletion
    {
        /// <summary>每次都登记续接。</summary>
        public bool IsCompleted => false;
        /// <summary>保留本次登记动作。</summary>
        public SafeAwaiter GetAwaiter() => this;
        /// <summary>正常恢复后没有额外结果。</summary>
        public void GetResult() { }
        /// <summary>把编译器传入的续接交给用例。</summary>
        public void OnCompleted(Action callback) => register(callback);
    }

    /// <summary>选择关键通知入口，或模拟等待器已完成的同步快路径。</summary>
    private readonly struct CriticalAwaiter(Action<Action> register, bool complete) : ICriticalNotifyCompletion
    {
        /// <summary>同步完成时不应登记任何续接。</summary>
        public bool IsCompleted => complete;
        /// <summary>保留本次登记动作与完成状态。</summary>
        public CriticalAwaiter GetAwaiter() => this;
        /// <summary>取得无返回值的结果。</summary>
        public void GetResult() { }
        /// <summary>普通注册也保留传入的回调。</summary>
        public void OnCompleted(Action callback) => register(callback);
        /// <summary>交付本挂起点的关键通知回调。</summary>
        public void UnsafeOnCompleted(Action callback) => register(callback);
    }

    /// <summary>把主动让出的回调与状态一起交付给受控调度方。</summary>
    internal sealed class PostingContext(Action<Action> post) : SynchronizationContext
    {
        /// <summary>在之后由用例指定的线程恢复实际的投递参数。</summary>
        public override void Post(SendOrPostCallback callback, object? state) => post(() => callback(state));
    }
}
