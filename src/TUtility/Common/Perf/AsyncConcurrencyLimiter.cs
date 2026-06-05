using System.Runtime.CompilerServices;
using System.Threading.Tasks.Sources;
using TouchSocket.Core;

namespace TUtility;

/// <summary>
/// 异步并发限制器。
/// </summary>
public sealed class AsyncConcurrencyLimiter : SafetyDestructionDisposableObject
{
    const int MaxPoolSize = 1024;

    /// <summary>最大并发数</summary>
    public readonly int MaxCount;
    private int _currentCount;

    private readonly Queue<Waiter> _waiters = new();
    private readonly Stack<Waiter> _pool = new();

    private readonly object _lock = new();

    /// <summary>
    /// 初始化异步并发限制器。
    /// </summary>
    /// <param name="maxCount">最大并发数。</param>
    public AsyncConcurrencyLimiter(int maxCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCount);
        MaxCount = maxCount;
    }

    /// <summary>
    /// 等待获取许可。
    /// </summary>
    /// <returns>等待任务。</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask WaitAsync()
    {
        ObjectDisposedException.ThrowIf(DisposedValue, nameof(AsyncConcurrencyLimiter));

        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(DisposedValue, nameof(AsyncConcurrencyLimiter));
            if (_currentCount < MaxCount)
            {
                _currentCount++;
                return default;
            }

            var w = RentWaiter();
            _waiters.Enqueue(w);
            return new ValueTask(w, w.Version);
        }
    }

    /// <summary>
    /// 释放许可。
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Release()
    {
        if (DisposedValue)
        {
            return;
        }
        Waiter? w = null;

        lock (_lock)
        {
            if (_waiters.Count > 0)
            {
                w = _waiters.Dequeue();
            }
            else
            {
                if (_currentCount > 0)
                    _currentCount--;
                return;
            }
        }

        // 放在锁外完成
        w.SetResult();
    }

    /// <summary>
    /// 安全释放资源。
    /// </summary>
    /// <param name="disposing">是否释放。</param>
    protected override void SafetyDispose(bool disposing)
    {
        lock (_lock)
        {
            while (_waiters.Count > 0)
            {
                var w = _waiters.Dequeue();
                w.TrySetCanceled();
            }
            _pool.Clear();
            _currentCount = 0;
        }
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Waiter RentWaiter()
    {
        if (_pool.Count > 0)
        {
            var w = _pool.Pop();
            w.Reset(this);
            return w;
        }

        return new Waiter(this);
    }

    private void Return(Waiter waiter)
    {
        if (_pool.Count < MaxPoolSize)
            _pool.Push(waiter);
    }

    // -------------------------

    private sealed class Waiter : IValueTaskSource
    {
        private ManualResetValueTaskSourceCore<bool> _core;
        private AsyncConcurrencyLimiter _owner;

        public short Version => _core.Version;

        public Waiter(AsyncConcurrencyLimiter owner)
        {
            _owner = owner;
            _core.RunContinuationsAsynchronously = true;
        }

        public void Reset(AsyncConcurrencyLimiter owner)
        {
            _owner = owner;
            _core.Reset();
        }

        public void SetResult()
        {
            _core.SetResult(true);
        }

        void IValueTaskSource.GetResult(short token)
        {
            try
            {
                _core.GetResult(token);
            }
            finally
            {
                // 归还对象池
                lock (_owner._lock)
                {
                    if (!_owner.DisposedValue)
                        _owner.Return(this);
                }
            }
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void TrySetCanceled(CancellationToken cancellationToken = default)
          => _core.SetException(new OperationCanceledException(cancellationToken));
        ValueTaskSourceStatus IValueTaskSource.GetStatus(short token)
            => _core.GetStatus(token);

        void IValueTaskSource.OnCompleted(
            Action<object?> continuation,
            object? state,
            short token,
            ValueTaskSourceOnCompletedFlags flags)
            => _core.OnCompleted(continuation, state, token, flags);
    }
}