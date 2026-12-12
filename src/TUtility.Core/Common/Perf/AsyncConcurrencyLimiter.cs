using System.Runtime.CompilerServices;

namespace TUtility;

/// <summary>按先进先出顺序分配异步许可，复用已经消费完成的等待节点。</summary>
/// <remarks>
/// 每个返回的 ValueTask 只能等待一次；成功取得许可后由调用方负责 Release。多余的 Release 不增加容量。
/// 立即取得许可不创建等待节点；排队复用已消费节点，首次分配、池扩容、取消异常及调用方的异步状态仍可能分配内存。
/// </remarks>
public sealed partial class AsyncConcurrencyLimiter : SafetyDestructionDisposableObject
{
    const int MaxPoolSize = 1024;

    /// <summary>最大并发数。</summary>
    public readonly int MaxCount;
    private int _currentCount;
    /// <summary>待分配许可的队首，取消时可直接移除所属节点。</summary>
    private Waiter? _firstWaiter;
    /// <summary>新等待者追加到队尾，避免后到请求越过已排队请求。</summary>
    private Waiter? _lastWaiter;
    private readonly Stack<Waiter> _pool = new();
    private readonly object _lock = new();

    /// <summary>创建初始全部许可可用的并发限制器。</summary>
    /// <param name="maxCount">大于零的最大并发数。</param>
    public AsyncConcurrencyLimiter(int maxCount) : this(maxCount, maxCount) { }

    /// <summary>创建指定初始可用许可数的限制器；零许可可用于由 Release 唤醒的信号。</summary>
    /// <param name="maxCount">大于零的最大许可数。</param>
    /// <param name="initialCount">初始可用许可数，范围为零到最大许可数。</param>
    public AsyncConcurrencyLimiter(int maxCount, int initialCount)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCount);
        ArgumentOutOfRangeException.ThrowIfNegative(initialCount);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(initialCount, maxCount);
        MaxCount = maxCount;
        _currentCount = maxCount - initialCount;
    }

    /// <summary>当前尚未分配的许可数；快照不能替代原子的等待操作。</summary>
    public int CurrentCount
    {
        get { lock (_lock) return MaxCount - _currentCount; }
    }

    /// <summary>等待获取许可，取得后由调用方释放。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask WaitAsync() => WaitAsync(CancellationToken.None);

    /// <summary>等待获取许可；取消只撤回仍在排队的等待者，不收回已经分配的许可。</summary>
    /// <param name="cancellationToken">用于取消排队的令牌。</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueTask WaitAsync(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(DisposedValue, nameof(AsyncConcurrencyLimiter));
        if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled(cancellationToken);
        var waiter = WaitCore(Timeout.Infinite, cancellationToken, out _);
        return waiter is null ? default : new ValueTask(waiter, waiter.Version);
    }

    /// <summary>在指定毫秒数内等待许可；超时返回 false，取消排队则抛出取消异常。</summary>
    /// <param name="millisecondsTimeout">等待毫秒数，-1 表示无限等待，0 表示仅尝试立即取得。</param>
    /// <param name="cancellationToken">用于取消排队的令牌。</param>
    public ValueTask<bool> WaitAsync(int millisecondsTimeout, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(millisecondsTimeout, Timeout.Infinite);
        ObjectDisposedException.ThrowIf(DisposedValue, nameof(AsyncConcurrencyLimiter));
        if (cancellationToken.IsCancellationRequested) return ValueTask.FromCanceled<bool>(cancellationToken);
        var waiter = WaitCore(millisecondsTimeout, cancellationToken, out var acquired);
        return waiter is null ? new ValueTask<bool>(acquired) : new ValueTask<bool>(waiter, waiter.Version);
    }

    /// <summary>在同一锁内分配许可或登记等待，避免取消与释放之间丢失许可。</summary>
    private Waiter? WaitCore(int millisecondsTimeout, CancellationToken cancellationToken, out bool acquired)
    {
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(DisposedValue, nameof(AsyncConcurrencyLimiter));
            if (_currentCount < MaxCount)
            {
                _currentCount++;
                acquired = true;
                return null;
            }
            acquired = false;
            if (millisecondsTimeout == 0) return null;
            var waiter = RentWaiter();
            waiter.CancellationToken = cancellationToken;
            waiter.Previous = _lastWaiter;
            if (_lastWaiter is null) _firstWaiter = waiter;
            else _lastWaiter.Next = waiter;
            _lastWaiter = waiter;
            waiter.Queued = true;
            waiter.Register(millisecondsTimeout);
            return waiter;
        }
    }

    /// <summary>优先把许可交给最早的有效等待者；没有等待者时恢复一个可用许可。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Release()
    {
        lock (_lock)
        {
            if (DisposedValue) return;
            if (_firstWaiter is { } waiter)
            {
                RemoveWaiter(waiter);
                waiter.Complete(true);
            }
            else if (_currentCount > 0) _currentCount--;
        }
    }

    /// <summary>撤回全部排队等待并释放空闲节点的计时器；已分配许可的消费者自行结束。</summary>
    protected override void SafetyDispose(bool disposing)
    {
        lock (_lock)
        {
            while (_firstWaiter is { } waiter)
            {
                RemoveWaiter(waiter);
                waiter.CompleteCanceled();
            }
            while (_pool.TryPop(out var waiter)) waiter.DisposeTimer();
            _currentCount = 0;
        }
    }

    /// <summary>只复用已经消费结果且注销取消回调的节点。</summary>
    private Waiter RentWaiter() => _pool.TryPop(out var waiter) ? waiter : new Waiter(this);

    /// <summary>移除一个仍排队的节点，调用方必须持有队列锁。</summary>
    private void RemoveWaiter(Waiter waiter)
    {
        if (waiter.Previous is null) _firstWaiter = waiter.Next;
        else waiter.Previous.Next = waiter.Next;
        if (waiter.Next is null) _lastWaiter = waiter.Previous;
        else waiter.Next.Previous = waiter.Previous;
        waiter.Previous = waiter.Next = null;
        waiter.Queued = false;
    }

    /// <summary>消费完成后清除续接上下文和异常再有界回收节点，过量或已退场节点直接释放计时器。</summary>
    private void Return(Waiter waiter)
    {
        lock (_lock)
        {
            waiter.Reset();
            if (!DisposedValue && _pool.Count < MaxPoolSize) _pool.Push(waiter);
            else waiter.DisposeTimer();
        }
    }

}
