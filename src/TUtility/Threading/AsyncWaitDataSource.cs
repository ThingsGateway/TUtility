using System.Threading.Tasks.Sources;

using TouchSocket.Core;

namespace TUtility;

/// <summary>池化的单消费者等待源。共享所属池的锁，归还必须同时满足回调清理和消费条件。</summary>
/// <typeparam name="T">请求和响应数据类型。</typeparam>
internal sealed class AsyncWaitDataSource<T> : IValueTaskSource<WaitDataStatus>, IThreadPoolWorkItem
{
    /// <summary>等待源只持有一个池引用，按需取得共享锁并调用移除和归还操作。</summary>
    private readonly IWaitOwner<T> _owner;
    /// <summary>当前消费者是否选择只返回状态。选择异常模式时在消费端抛出。</summary>
    private bool _statusOnly;
    /// <summary>默认调度时由等待源自己充当线程池工作项，派发前保留续体及其状态。</summary>
    private Action<object?>? _continuation;
    /// <summary>随续体一起在池锁内摘取，避免下个租期保留调用方状态。</summary>
    private object? _continuationState;
    /// <summary>核心保存完成状态和版本，负责恢复需要执行上下文或自定义调度器的续体。</summary>
    private ManualResetValueTaskSourceCore<WaitDataStatus> _core;
    /// <summary>租期编号独立于签名和任务的短版本号。</summary>
    private long _generation;
    /// <summary>当前协议签名。</summary>
    private int _sign;

    /// <summary>池锁内设置的单调毫秒期限，零表示本租期无须超时检查。</summary>
    internal long ExpiresAt;
    /// <summary>待发送数据和仍由租约持有的响应。</summary>
    private T? _pendingData, _completedData;
    /// <summary>当前租期的完成结果。</summary>
    private WaitDataStatus _status;
    /// <summary>完成、等待和消费资格各限一次。</summary>
    private bool _completed, _waitStarted, _continuationRegistered, _resultConsumed;
    /// <summary>关闭登记后仍可能有未退出的回调或未消费的结果。</summary>
    private bool _disposed, _cleanupCompleted;
    /// <summary>最多三个独立取消来源，不创建链接令牌。</summary>
    private CancellationTokenRegistration _registration1, _registration2, _registration3;

    /// <summary>池首次扩容时建立等待源，后续只变更租期和数据。</summary>
    internal AsyncWaitDataSource(IWaitOwner<T> owner)
    {
        _owner = owner;
        _core.RunContinuationsAsynchronously = true;
    }

    /// <summary>在池锁内取出当前租期的值副本。</summary>
    internal AsyncWaitLease<T> Lease => new(this, _generation, _sign);

    /// <summary>池锁内初始化新租期，已归还的等待源没有残留回调和响应。</summary>
    internal AsyncWaitLease<T> Rent(int sign, T? pending)
    {
        _generation = checked(_generation + 1);
        _sign = sign;
        ExpiresAt = 0;
        _pendingData = pending;
        _status = WaitDataStatus.Default;
        _statusOnly = _completed = _waitStarted = _continuationRegistered = _resultConsumed = _disposed = _cleanupCompleted = false;
        return Lease;
    }

    /// <summary>核对代次与释放状态，响应最多转移一次。</summary>
    internal T? GetCompletedData(long generation, bool transfer)
    {
        lock (_owner.Gate)
        {
            if (_generation != generation || _disposed) return default;
            var result = _completedData;
            if (transfer) _completedData = default;
            return result;
        }
    }

    /// <summary>旧租约不得读取后续请求的原始数据。</summary>
    internal T? GetPendingData(long generation)
    {
        lock (_owner.Gate) return _generation == generation && !_disposed ? _pendingData : default;
    }

    /// <summary>旧租约及已释放租约均报告已释放。</summary>
    internal WaitDataStatus GetStatus(long generation)
    {
        lock (_owner.Gate) return _generation == generation && !_disposed ? _status : WaitDataStatus.Disposed;
    }

    /// <summary>从外部持有的租约进入时必须核对长代次。</summary>
    internal bool Set(long generation, WaitDataStatus status, T result)
    {
        lock (_owner.Gate) return generation == _generation && SetCore(status, result);
    }

    /// <summary>池内交付已经持有锁。只发布一次状态，不在完成线程构造异常。</summary>
    internal bool SetCore(WaitDataStatus status, T result)
    {
        if (_completed || _disposed) return false;
        _completedData = result;
        _status = status;
        _completed = true;
        _core.SetResult(status);
        if (_continuation is not null)
            ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: false);
        return true;
    }

    /// <summary>同一临界区内取得消费权并登记三个令牌，已取消令牌的同步回调可重入该锁。</summary>
    /// <remarks>登记失败时任务尚未交给调用方，只有取得消费权的调用负责完成清理。</remarks>
    internal ValueTask<WaitDataStatus> WaitAsync(long generation, CancellationToken token1, CancellationToken token2, CancellationToken token3, bool statusOnly = false)
    {
        bool claimed = false;
        try
        {
            lock (_owner.Gate)
            {
                ObjectDisposedException.ThrowIf(_generation != generation || _disposed, this);
                if (_waitStarted) throw new InvalidOperationException("Only one wait is allowed per lease.");
                claimed = _waitStarted = true;
                _statusOnly = statusOnly;
                if (token1.CanBeCanceled && !_completed) _registration1 = Register(token1);
                if (token2.CanBeCanceled && !_completed) _registration2 = Register(token2);
                if (token3.CanBeCanceled && !_completed) _registration3 = Register(token3);
                return new ValueTask<WaitDataStatus>(this, _core.Version);
            }
        }
        catch when (claimed)
        {
            lock (_owner.Gate)
            {
                _resultConsumed = true;
                TryReturn();
            }
            Dispose(generation);
            throw;
        }
    }

    /// <summary>无闭包注册，归还前确保所有已启动回调都已退出。</summary>
    private CancellationTokenRegistration Register(CancellationToken token) =>
        token.UnsafeRegister(static state =>
        {
            var source = (AsyncWaitDataSource<T>)state!;
            lock (source._owner.Gate) source.SetCore(WaitDataStatus.Canceled, default!);
        }, this);

    /// <summary>常规路径非阻塞摘除回调，正在执行的回调及外部响应清理均留到锁外处理。</summary>
    internal void Dispose(long generation)
    {
        IDisposable? abandoned;
        CancellationTokenRegistration first, second, third;
        lock (_owner.Gate)
        {
            if (_generation != generation || _disposed) return;
            if (!_completed) SetCore(WaitDataStatus.Canceled, default!);
            _disposed = true;
            _owner.Remove(this);
            abandoned = _completedData as IDisposable;
            _completedData = _pendingData = default;
            first = _registration1;
            second = _registration2;
            third = _registration3;
            _registration1 = _registration2 = _registration3 = default;
            if (abandoned is null && Detached(first) && Detached(second) && Detached(third))
            {
                FinishCleanup();
                return;
            }
        }
        try
        {
            first.Dispose();
            second.Dispose();
            third.Dispose();
            abandoned?.Dispose();
        }
        finally
        {
            lock (_owner.Gate) FinishCleanup();
        }
    }

    /// <summary>取消回调可能正等待同一把锁。注销失败时必须出锁再同步排空。</summary>
    private static bool Detached(CancellationTokenRegistration registration) =>
        registration == default || registration.Unregister();

    /// <summary>清理和消费中最后到达的一方负责归还。未发出任务则无需等待消费。</summary>
    private void FinishCleanup()
    {
        _cleanupCompleted = true;
        TryReturn();
    }

    /// <summary>清理、消费和续体摘取在池锁内各完成一次，最后到达的一方才能重置任务版本并归还。</summary>
    private void TryReturn()
    {
        if (!_cleanupCompleted || (_waitStarted && !_resultConsumed) || _continuation is not null)
            return;
        _core.Reset();
        _owner.Return(this);
    }

    /// <summary>先完整消费一次任务并处理延迟归还，锁外按原契约抛出取消或超时异常。</summary>
    WaitDataStatus IValueTaskSource<WaitDataStatus>.GetResult(short token)
    {
        WaitDataStatus status;
        bool statusOnly;
        lock (_owner.Gate)
        {
            if (_resultConsumed || !_waitStarted || !_completed)
                throw new InvalidOperationException("The wait is pending or already consumed.");
            status = _core.GetResult(token);
            statusOnly = _statusOnly;
            _resultConsumed = true;
            TryReturn();
        }
        if (statusOnly) return status;
        if (status == WaitDataStatus.Canceled) throw new OperationCanceledException();
        if (status == WaitDataStatus.Overtime) throw new TimeoutException();
        return status;
    }

    /// <summary>向 ValueTask 和 AsTask 暴露正确的已取消或已失败状态，保留版本校验。</summary>
    ValueTaskSourceStatus IValueTaskSource<WaitDataStatus>.GetStatus(short token)
    {
        lock (_owner.Gate)
        {
            var actual = _core.GetStatus(token);
            if (_statusOnly || actual == ValueTaskSourceStatus.Pending) return actual;
            return _status switch
            {
                WaitDataStatus.Canceled => ValueTaskSourceStatus.Canceled,
                WaitDataStatus.Overtime => ValueTaskSourceStatus.Faulted,
                _ => actual
            };
        }
    }

    /// <summary>在池锁内摘取当前租期的续体，锁外执行，消费期间允许等待源安全复用。</summary>
    void IThreadPoolWorkItem.Execute()
    {
        Action<object?> continuation;
        object? state;
        lock (_owner.Gate)
        {
            continuation = _continuation!;
            state = _continuationState;
            _continuation = null;
            _continuationState = null;
            TryReturn();
        }
        continuation(state);
    }

    /// <summary>默认续体直接排队，显式上下文交给任务核心。完成和登记中后到的一方负责派发。</summary>
    void IValueTaskSource<WaitDataStatus>.OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
    {
        lock (_owner.Gate)
        {
            _core.GetStatus(token);
            if (_continuationRegistered || _resultConsumed)
                throw new InvalidOperationException("The continuation was already registered or consumed.");
            _continuationRegistered = true;
            if ((flags & ValueTaskSourceOnCompletedFlags.FlowExecutionContext) != 0
                || ((flags & ValueTaskSourceOnCompletedFlags.UseSchedulingContext) != 0
                    && ((SynchronizationContext.Current is { } context && context.GetType() != typeof(SynchronizationContext))
                        || TaskScheduler.Current != TaskScheduler.Default)))
            {
                _core.OnCompleted(continuation, state, token, flags);
                return;
            }

            _continuation = continuation;
            _continuationState = state;
            if (_completed)
                ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: false);
        }
    }
}