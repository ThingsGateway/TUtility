using System.Threading.Tasks.Sources;

namespace TUtility;

public sealed partial class AsyncConcurrencyLimiter
{
    /// <summary>同时承载无期限和定时等待的单次结果；结果消费后才能进入空闲池。</summary>
    private sealed class Waiter : IValueTaskSource, IValueTaskSource<bool>, IThreadPoolWorkItem
    {
        private ManualResetValueTaskSourceCore<bool> _core;
        private readonly AsyncConcurrencyLimiter _owner;
        /// <summary>默认调度直接排入本节点，保留单个消费者的回调和状态直到线程池取走。</summary>
        private Action<object?>? _continuation;
        /// <summary>与回调一同摘取，避免复用节点时保留上一次等待的状态。</summary>
        private object? _continuationState;
        /// <summary>两种等待接口和调度路径共用同一个续体登记资格。</summary>
        private bool _continuationRegistered;
        /// <summary>取消登记必须在节点重新出租前完成注销。</summary>
        private CancellationTokenRegistration _registration;
        /// <summary>按需创建并复用的单次计时器，停用时仍可能存在迟到回调。</summary>
        private Timer? _timer;
        /// <summary>当前租约的单调时钟截止点；最大值表示没有有效超时。</summary>
        private long _deadline = long.MaxValue;
        /// <summary>当前节点的前驱，只在所属限制器锁内读写。</summary>
        internal Waiter? Previous;
        /// <summary>当前节点的后继，只在所属限制器锁内读写。</summary>
        internal Waiter? Next;
        /// <summary>当前租约是否仍在许可队列内。</summary>
        internal bool Queued;
        /// <summary>所属等待的取消令牌，用于保留取消异常的身份。</summary>
        internal CancellationToken CancellationToken;
        /// <summary>当前单次结果的版本，防止旧 ValueTask 读取新结果。</summary>
        public short Version => _core.Version;

        /// <summary>创建异步续接节点，完成结果时不在队列锁内执行消费者代码。</summary>
        internal Waiter(AsyncConcurrencyLimiter owner)
        {
            _owner = owner;
            _core.RunContinuationsAsynchronously = true;
        }

        /// <summary>结果消费且取消回调退出后立即清除续接上下文和异常，避免空闲节点保留上一请求。</summary>
        internal void Reset()
        {
            _continuationRegistered = false;
            _core.Reset();
        }

        /// <summary>登记取消及正超时；同步触发的取消可以在计时器启动前撤回当前节点。</summary>
        internal void Register(int millisecondsTimeout)
        {
            if (CancellationToken.CanBeCanceled)
                _registration = CancellationToken.UnsafeRegister(static state => ((Waiter)state!).Cancel(), this);
            if (!Queued || millisecondsTimeout == Timeout.Infinite) return;
            _deadline = Environment.TickCount64 + millisecondsTimeout;
            if (_timer is null)
            {
                if (ExecutionContext.IsFlowSuppressed()) CreateTimer();
                else
                {
                    using var flow = ExecutionContext.SuppressFlow();
                    CreateTimer();
                }
            }
            _timer!.Change(millisecondsTimeout, Timeout.Infinite);
        }

        /// <summary>计时器仅读取节点状态，不保留创建请求的执行上下文。</summary>
        private void CreateTimer() => _timer = new Timer(static state => ((Waiter)state!).OnTimeout(), this, Timeout.Infinite, Timeout.Infinite);

        /// <summary>取消仅能移除仍排队的当前租约，释放先完成时保留已经取得的许可。</summary>
        private void Cancel()
        {
            lock (_owner._lock)
            {
                if (!Queued) return;
                _owner.RemoveWaiter(this);
                CompleteCanceled();
            }
        }

        /// <summary>核对当前截止点，过早回调按剩余时间重新登记，旧回调不能提前结束后续租约。</summary>
        private void OnTimeout()
        {
            lock (_owner._lock)
            {
                if (!Queued || _deadline == long.MaxValue) return;
                var remaining = _deadline - Environment.TickCount64;
                if (remaining > 0)
                {
                    _timer!.Change((int)Math.Min(remaining, int.MaxValue), Timeout.Infinite);
                    return;
                }
                _owner.RemoveWaiter(this);
                Complete(false);
            }
        }

        /// <summary>在队列锁内停用本次超时并发布取得许可或超时结果。</summary>
        internal void Complete(bool acquired)
        {
            StopTimer();
            _core.SetResult(acquired);
            if (_continuation is not null)
                ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: true);
        }

        /// <summary>在队列锁内终止本次等待，保留原取消令牌。</summary>
        internal void CompleteCanceled()
        {
            StopTimer();
            _core.SetException(new OperationCanceledException(CancellationToken));
            if (_continuation is not null)
                ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: true);
        }

        /// <summary>失效截止点先于停用计时器，迟到回调只能观察到失效或新租约的截止点。</summary>
        private void StopTimer()
        {
            _deadline = long.MaxValue;
            _timer?.Change(Timeout.Infinite, Timeout.Infinite);
        }

        /// <summary>永久退场时释放计时器资源。</summary>
        internal void DisposeTimer() => _timer?.Dispose();

        /// <summary>结果消费后等待取消回调退出，再清除请求身份并归还节点。</summary>
        private bool GetResult(short token)
        {
            try { return _core.GetResult(token); }
            finally
            {
                _registration.Dispose();
                _registration = default;
                CancellationToken = default;
                _owner.Return(this);
            }
        }

        /// <inheritdoc/>
        void IValueTaskSource.GetResult(short token) => GetResult(token);
        /// <inheritdoc/>
        bool IValueTaskSource<bool>.GetResult(short token) => GetResult(token);
        /// <inheritdoc/>
        ValueTaskSourceStatus IValueTaskSource.GetStatus(short token) => _core.GetStatus(token);
        /// <inheritdoc/>
        ValueTaskSourceStatus IValueTaskSource<bool>.GetStatus(short token) => _core.GetStatus(token);
        /// <summary>在限制器锁内协调登记和完成，后到的一方异步派发。需要恢复上下文时由运行时处理。</summary>
        public void OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
        {
            ArgumentNullException.ThrowIfNull(continuation);
            lock (_owner._lock)
            {
                var status = _core.GetStatus(token);
                if (_continuationRegistered)
                    throw new InvalidOperationException("The continuation was already registered.");
                _continuationRegistered = true;
                if (flags == ValueTaskSourceOnCompletedFlags.None)
                {
                    _continuation = continuation;
                    _continuationState = state;
                    if (status != ValueTaskSourceStatus.Pending)
                        ThreadPool.UnsafeQueueUserWorkItem(this, preferLocal: true);
                    return;
                }
            }
            _core.OnCompleted(continuation, state, token, flags);
        }

        /// <summary>调用前摘取全部状态，消费者可能在回调内归还并再次租用当前节点。</summary>
        void IThreadPoolWorkItem.Execute()
        {
            var continuation = _continuation!;
            var state = _continuationState;
            _continuation = null;
            _continuationState = null;
            continuation(state);
        }
    }
}
