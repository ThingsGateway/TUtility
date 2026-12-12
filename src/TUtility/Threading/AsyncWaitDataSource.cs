using System.Threading.Tasks.Sources;

using TouchSocket.Core;

namespace TUtility;

/// <summary>池化异步等待源；释放完成、取消回调退出且任务已消费后才允许再次租用。</summary>
/// <typeparam name="T">当前租期的请求与响应数据类型。</typeparam>
internal sealed class AsyncWaitDataSource<T> : IValueTaskSource<WaitDataStatus>, IThreadPoolWorkItem
{
    /// <summary>保护租期、完成、响应交接和归还条件，不在此锁内进入等待池锁。</summary>
    private readonly object _sync = new();

    /// <summary>由通道复用的登记移除委托和归还委托。</summary>
    private readonly Action<AsyncWaitLease<T>> _remove;
    private readonly Action<AsyncWaitDataSource<T>> _return;

    /// <summary>复用完成状态与续体槽位，不重复保存响应对象。</summary>
    private ManualResetValueTaskSourceCore<WaitDataStatus> _core;

    /// <summary>租期身份与协议签名；长租期编号不随任务源的短版本号回绕。</summary>
    private long _generation;
    private int _sign;

    /// <summary>当前请求的输入与尚未转交的响应，归还前必须清空。</summary>
    private T? _pendingData, _completedData;

    /// <summary>当前请求的完成结果。</summary>
    private WaitDataStatus _status;
    private bool _completed;

    /// <summary>分别跟踪任务消费和清理完成，防止释放早于消费时提前复用。</summary>
    private bool _waitStarted, _resultConsumed, _disposed, _cleanupCompleted, _returned;

    /// <summary>默认线程池上的续体由等待源自身派发，排队期间禁止归还或复用。</summary>
    private Action<object?>? _continuation;
    /// <summary>仅保留到续体开始执行的消费者状态，不随等待源入池。</summary>
    private object? _continuationState;
    /// <summary>即使请求已经完成，同一租期也只能登记一个续体。</summary>
    private bool _continuationRegistered;
    /// <summary>线程池尚未摘取续体时阻止等待源提前归还。</summary>
    private bool _continuationQueued;

    /// <summary>归还前同步撤销并等待在途取消回调，不为每次注册分配租约盒。</summary>
    private CancellationTokenRegistration _registration1, _registration2, _registration3;

    /// <summary>首次分配等待源时绑定所属通道，后续请求只重置状态。</summary>
    internal AsyncWaitDataSource(Action<AsyncWaitLease<T>> remove, Action<AsyncWaitDataSource<T>> returnToPool)
    {
        _remove = remove;
        _return = returnToPool;
        _core.RunContinuationsAsynchronously = true;
    }

    /// <summary>在登记锁内开启新租期，旧租约从此无法访问或完成该源。</summary>
    internal AsyncWaitLease<T> Rent(int sign, T? pendingData)
    {
        lock (_sync)
        {
            _generation = checked(_generation + 1);
            _sign = sign;
            _pendingData = pendingData;
            _status = WaitDataStatus.Default;
            _completed = _waitStarted = _resultConsumed = _disposed = _cleanupCompleted = _returned = false;
            _continuationRegistered = false;
            return new AsyncWaitLease<T>(this, _generation, sign);
        }
    }

    /// <summary>在同一临界区内校验租期并读取或转移响应所有权。</summary>
    internal T? GetCompletedData(long generation, bool transfer)
    {
        lock (_sync)
        {
            if (_generation != generation || _disposed)
                return default;
            var result = _completedData;
            if (transfer)
                _completedData = default;
            return result;
        }
    }

    /// <summary>旧租约不能读取后续请求的原始数据。</summary>
    internal T? GetPendingData(long generation)
    {
        lock (_sync)
            return _generation == generation && !_disposed ? _pendingData : default;
    }

    /// <summary>完成状态和租期在同一锁内读取，避免复用期间读到其他请求。</summary>
    internal WaitDataStatus GetStatus(long generation)
    {
        lock (_sync)
            return _generation != generation || _disposed ? WaitDataStatus.Disposed : _status;
    }

    /// <summary>响应、超时和主动取消均须持有本次租期才能完成请求。</summary>
    internal bool Set(long generation, WaitDataStatus status, T result)
    {
        lock (_sync)
        {
            if (_generation != generation || _disposed || _completed)
                return false;
            Complete(status, result);
            return true;
        }
    }

    /// <summary>仅在源锁内发布一次完成；续体异步调度，避免在锁内执行消费代码。</summary>
    private void Complete(WaitDataStatus status, T result)
    {
        _completedData = result;
        _status = status;
        _completed = true;
        if (status == WaitDataStatus.Canceled)
            _core.SetException(new OperationCanceledException());
        else if (status == WaitDataStatus.Overtime)
            _core.SetException(new TimeoutException());
        else
            _core.SetResult(status);
        if (_continuation != null)
            QueueContinuation();
    }

    /// <summary>在源锁内提交唯一续体；使用等待源本身作为线程池工作项，且不在锁内执行消费代码。</summary>
    private void QueueContinuation()
    {
        _continuationQueued = true;
        ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: false);
    }

    /// <summary>先摘取旧租期的续体引用再执行；消费或释放即使发生在回调内，也不会清理新租期状态。</summary>
    void IThreadPoolWorkItem.Execute()
    {
        Action<object?>? continuation;
        object? state;
        long generation;
        lock (_sync)
        {
            continuation = _continuation;
            state = _continuationState;
            generation = _generation;
            _continuation = null;
            _continuationState = null;
            _continuationQueued = false;
        }
        try
        {
            continuation!(state);
        }
        finally
        {
            ReturnIfReady(generation);
        }
    }

    /// <summary>先占用任务消费权，再登记取消回调，使并发释放必须等到本次任务消费结束。</summary>
    internal ValueTask<WaitDataStatus> WaitAsync(long generation, CancellationToken token1, CancellationToken token2, CancellationToken token3)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_generation != generation || _disposed, this);
            if (_waitStarted)
                throw new InvalidOperationException("The same request can only be waited for once.");
            _waitStarted = true;
        }

        try
        {
            RegisterToken(token1, ref _registration1);
            RegisterToken(token2, ref _registration2);
            RegisterToken(token3, ref _registration3);
            return new ValueTask<WaitDataStatus>(this, _core.Version);
        }
        catch
        {
            lock (_sync)
                _resultConsumed = true;
            Dispose(generation);
            ReturnIfReady(generation);
            throw;
        }
    }

    /// <summary>登记失败或请求已结束时等待新回调退出，保证任务交出前没有未跟踪的取消回调。</summary>
    private void RegisterToken(CancellationToken token, ref CancellationTokenRegistration target)
    {
        if (!token.CanBeCanceled)
            return;
        lock (_sync)
        {
            if (_completed || _disposed)
                return;
        }

        var registration = token.UnsafeRegister(static state => ((AsyncWaitDataSource<T>)state!).CancelFromToken(), this);
        lock (_sync)
        {
            if (!_completed && !_disposed)
            {
                target = registration;
                return;
            }
        }
        registration.Dispose();
    }

    /// <summary>回调只完成请求；清理会等待本回调退出，所以它不能跨越等待源的租期。</summary>
    private void CancelFromToken()
    {
        lock (_sync)
        {
            if (!_completed && !_disposed)
                Complete(WaitDataStatus.Canceled, default!);
        }
    }

    /// <summary>摘除登记并清理取消回调及未转交响应；清理期间仍禁止等待源入池。</summary>
    internal void Dispose(long generation)
    {
        T? abandoned;
        AsyncWaitLease<T> lease;
        CancellationTokenRegistration registration1, registration2, registration3;
        lock (_sync)
        {
            if (_generation != generation || _disposed)
                return;
            if (!_completed)
                Complete(WaitDataStatus.Canceled, default!);
            _disposed = true;
            lease = new AsyncWaitLease<T>(this, generation, _sign);
            abandoned = _completedData;
            _completedData = _pendingData = default;
            registration1 = _registration1;
            registration2 = _registration2;
            registration3 = _registration3;
            _registration1 = _registration2 = _registration3 = default;
        }

        try
        {
            _remove(lease);
            registration1.Dispose();
            registration2.Dispose();
            registration3.Dispose();
            if (abandoned is IDisposable disposable)
                disposable.Dispose();
        }
        finally
        {
            lock (_sync)
                _cleanupCompleted = true;
            ReturnIfReady(generation);
        }
    }

    /// <summary>任务消费与清理均结束后只归还一次，同时清空续体和异常引用，避免池长期保留对象图。</summary>
    private void ReturnIfReady(long generation)
    {
        lock (_sync)
        {
            if (_generation != generation || _returned || !_cleanupCompleted || _continuationQueued || (_waitStarted && !_resultConsumed))
                return;
            _returned = true;
            _core.Reset();
        }
        _return(this);
    }

    /// <summary>成功、取消和超时均消费任务；尚未完成或无效的读取不能提前归还等待源。</summary>
    WaitDataStatus IValueTaskSource<WaitDataStatus>.GetResult(short token)
    {
        long generation = 0;
        try
        {
            lock (_sync)
            {
                if (_resultConsumed || _core.GetStatus(token) == ValueTaskSourceStatus.Pending)
                    throw new InvalidOperationException("The waiting task has not been completed or has been consumed.");
                generation = _generation;
                try
                {
                    return _core.GetResult(token);
                }
                finally
                {
                    _resultConsumed = true;
                }
            }
        }
        finally
        {
            if (generation != 0)
                ReturnIfReady(generation);
        }
    }

    /// <summary>按任务版本查询状态，旧任务不能观察复用后的源。</summary>
    ValueTaskSourceStatus IValueTaskSource<WaitDataStatus>.GetStatus(short token)
    {
        lock (_sync)
            return _core.GetStatus(token);
    }

    /// <summary>默认续体由等待源直接异步派发；显式执行上下文和自定义调度仍由任务源恢复。</summary>
    void IValueTaskSource<WaitDataStatus>.OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
    {
        lock (_sync)
        {
            _core.GetStatus(token);
            if (_continuationRegistered || _resultConsumed)
                throw new InvalidOperationException("The waiting task continuation has already been registered or consumed.");
            _continuationRegistered = true;
            if ((flags & ValueTaskSourceOnCompletedFlags.FlowExecutionContext) != 0
                || ((flags & ValueTaskSourceOnCompletedFlags.UseSchedulingContext) != 0
                    && ((SynchronizationContext.Current != null && SynchronizationContext.Current.GetType() != typeof(SynchronizationContext))
                        || TaskScheduler.Current != TaskScheduler.Default)))
            {
                _core.OnCompleted(continuation, state, token, flags);
                return;
            }

            _continuation = continuation;
            _continuationState = state;
            if (_completed)
                QueueContinuation();
        }
    }
}
