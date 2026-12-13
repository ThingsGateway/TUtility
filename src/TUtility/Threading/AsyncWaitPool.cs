using System.Buffers;
using TouchSocket.Core;

namespace TUtility;

/// <summary>按签名登记请求。等待源和登记表共用一把锁，旧租期仍通过代次隔离。</summary>
/// <typeparam name="T">带有协议签名的响应类型。</typeparam>
public sealed class AsyncWaitPool<T> : IDisposable, IWaitOwner<T> where T : class, IWaitHandle
{
    /// <summary>串行化登记、完成、移除、超时及复用，锁外等待取消回调退出。</summary>
    private readonly Lock _sync = new();

    /// <summary>所有源共用同一把锁。</summary>
    Lock IWaitOwner<T>.Gate => _sync;

    /// <summary>登记表只保存源引用，租约在锁内按当前代次构造。</summary>
    private readonly Dictionary<int, AsyncWaitDataSource<T>> _waiting = new();

    /// <summary>当前仍需超时检查的请求数，只有从零和回到零时才修改共享登记表。</summary>
    private int _timedCount;

    /// <summary>共享调度表的下标，仅由调度表锁保护。未登记时为负数。</summary>
    internal int TimerIndex = -1;

    /// <summary>空闲源缓存只随实际峰值增长，并受每池独立上限约束。</summary>
    private readonly Stack<AsyncWaitDataSource<T>> _available = new();
    /// <summary>限制空闲保留量，不限制并发。</summary>
    private readonly int _retention;
    /// <summary>包含两个端点的签名范围。</summary>
    private readonly int _minSign, _maxSign;
    /// <summary>上一次自动分配的签名。</summary>
    private int _currentSign;
    /// <summary>关闭后禁止新登记和归还缓存。</summary>
    private bool _disposed;

    /// <summary>默认按真实峰值复用，调用方可以显式指定上限或在空闲时收回缓存。</summary>
    public AsyncWaitPool(int minSign = 1, int maxSign = int.MaxValue) : this(minSign, maxSign, int.MaxValue) { }

    /// <summary>控制每个通道保留的空闲源上限，构造时不预分配。</summary>
    public AsyncWaitPool(int minSign, int maxSign, int retention)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minSign, maxSign);
        ArgumentOutOfRangeException.ThrowIfNegative(retention);
        _minSign = _currentSign = minSign;
        _maxSign = maxSign;
        _retention = retention;
    }

    /// <summary>登记没有超时的请求。</summary>
    public AsyncWaitLease<T> GetWaitDataAsync(T result, bool autoSign = true) => GetWaitDataAsync(result, 0, autoSign);

    /// <summary>登记前写入自动签名，赋值失败时不发布请求。</summary>
    /// <remarks>外部签名属性可能重入登记或关闭通道，访问后需要再次确认池和签名可用。</remarks>
    public AsyncWaitLease<T> GetWaitDataAsync(T result, int timeout, bool autoSign = true)
    {
        ArgumentNullException.ThrowIfNull(result);
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            int sign = autoSign ? NextSign() : result.Sign;
            if (autoSign) result.Sign = sign;
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_waiting.ContainsKey(sign))
                throw new InvalidOperationException($"The sign '{sign}' is already in use.");
            return Register(sign, result, timeout);
        }
    }

    /// <summary>自动分配签名，无需设置期限。</summary>
    public AsyncWaitLease<T> GetWaitDataAsync(out int sign) => GetWaitDataAsync(out sign, 0);

    /// <summary>分配到发布之间不调用外部代码，直接使用已确认空闲的签名。</summary>
    public AsyncWaitLease<T> GetWaitDataAsync(out int sign, int timeout)
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            sign = NextSign();
            return Register(sign, null, timeout);
        }
    }

    /// <summary>调用者持有池锁，当前签名尚未发布。</summary>
    private AsyncWaitLease<T> Register(int sign, T? pending, int timeout)
    {
        if (!_available.TryPop(out var source))
            source = new AsyncWaitDataSource<T>(this);
        var lease = source.Rent(sign, pending);
        _waiting.Add(sign, source);
        if (timeout > 0)
        {
            source.ExpiresAt = Runtime.TickCount64 + timeout;
            if (_timedCount++ == 0) DeadlineHub<T>.Attach(this);
        }
        return lease;
    }

    /// <summary>签名回绕时跳过所有在途请求，较宽的计算避免整数溢出。</summary>
    private int NextSign()
    {
        if (_waiting.Count >= (long)_maxSign - _minSign + 1)
            throw new InvalidOperationException("All request signatures of the current channel have been occupied.");
        do
        {
            _currentSign = _currentSign >= _maxSign ? _minSign : _currentSign + 1;
        }
        while (_waiting.ContainsKey(_currentSign));
        return _currentSign;
    }

    /// <summary>在同一临界区完成查找和交付，不在锁内调用响应的签名读取器。</summary>
    public bool Set(T result)
    {
        int sign = result.Sign;
        lock (_sync)
            return _waiting.TryGetValue(sign, out var source) && source.SetCore(WaitDataStatus.Success, result);
    }

    /// <summary>返回包含当前代次的租约副本。</summary>
    public bool TryGetDataAsync(int sign, out AsyncWaitLease<T> waitDataAsync)
    {
        lock (_sync)
        {
            if (_waiting.TryGetValue(sign, out var source))
            {
                waitDataAsync = source.Lease;
                return true;
            }
            waitDataAsync = default;
            return false;
        }
    }

    /// <summary>只在池锁内移除同一源，批量取消后重用相同签名不受旧请求影响。</summary>
    void IWaitOwner<T>.Remove(AsyncWaitDataSource<T> source)
    {
        var lease = source.Lease;
        if (!_waiting.TryGetValue(lease.Sign, out var current) || !ReferenceEquals(current, source))
            return;
        _waiting.Remove(lease.Sign);
        if (source.ExpiresAt != 0)
        {
            source.ExpiresAt = 0;
            if (--_timedCount == 0) DeadlineHub<T>.Detach(this);
        }
    }

    /// <summary>清理及消费均已完成，在同一临界区按容量决定是否保留。</summary>
    void IWaitOwner<T>.Return(AsyncWaitDataSource<T> source)
    {
        if (!_disposed && _available.Count < _retention)
            _available.Push(source);
    }

    /// <summary>只有未释放且到期的当前租约会被摘取，出锁后的代次校验防止旧超时跨请求生效。</summary>
    internal void Expire(long now)
    {
        AsyncWaitLease<T>[]? expired = null;
        int count = 0;
        lock (_sync)
        {
            if (_timedCount == 0 || _disposed) return;
            foreach (var source in _waiting.Values)
            {
                if (source.ExpiresAt == 0 || source.ExpiresAt > now) continue;
                expired ??= ArrayPool<AsyncWaitLease<T>>.Shared.Rent(_timedCount);
                expired[count++] = source.Lease;
                source.ExpiresAt = 0;
            }
            _timedCount -= count;
            if (_timedCount == 0) DeadlineHub<T>.Detach(this);
        }
        if (expired is null) return;
        try
        {
            for (int i = 0; i < count; i++) expired[i].Timeout();
        }
        finally
        {
            ArrayPool<AsyncWaitLease<T>>.Shared.Return(expired, clearArray: true);
        }
    }

    /// <summary>仅适合确定进入空闲期的通道。仍有在途请求时不改变池容量和请求状态。</summary>
    public bool TrimIdle()
    {
        lock (_sync)
        {
            if (_disposed || _waiting.Count != 0) return false;
            _available.Clear();
            _available.TrimExcess();
            _waiting.TrimExcess();
            return true;
        }
    }

    /// <summary>一次性摘下本批登记，旧请求只操作其自己的租约。</summary>
    public void CancelAll()
    {
        AsyncWaitLease<T>[] pending;
        int count = 0;
        lock (_sync)
        {
            if (_waiting.Count == 0) return;
            pending = ArrayPool<AsyncWaitLease<T>>.Shared.Rent(_waiting.Count);
            foreach (var source in _waiting.Values) pending[count++] = source.Lease;
            _waiting.Clear();
            if (_timedCount != 0)
            {
                _timedCount = 0;
                DeadlineHub<T>.Detach(this);
            }
        }
        try
        {
            for (int i = 0; i < count; i++) pending[i].Cancel();
        }
        finally
        {
            ArrayPool<AsyncWaitLease<T>>.Shared.Return(pending, clearArray: true);
        }
    }

    /// <summary>先关闭新登记，再将本池移出调度表并取消在途请求。旧快照不能再登记新任务。</summary>
    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            _available.Clear();
        }
        CancelAll();
    }
}