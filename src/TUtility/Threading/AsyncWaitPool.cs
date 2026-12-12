using TouchSocket.Core;

namespace TUtility;

/// <summary>
/// 按签名登记请求租约，复用等待源并用共享计时器处理超时。
/// </summary>
/// <typeparam name="T">带响应签名的引用类型。</typeparam>
public sealed class AsyncWaitPool<T> : IDisposable where T : class, IWaitHandle
{
    /// <summary>保护签名分配、请求字典和超时队列。</summary>
    private readonly object _sync = new();

    /// <summary>当前在途请求及其超时登记。</summary>
    private readonly Dictionary<int, AsyncWaitLease<T>> _waiting = new();
    private readonly PriorityQueue<AsyncWaitLease<T>, long> _timeouts = new();

    /// <summary>每个通道最多保留 256 个空闲等待源，避免并发峰值造成长期保留。</summary>
    private const int MaxRetainedSources = 256;
    private readonly Stack<AsyncWaitDataSource<T>> _available = new();

    /// <summary>复用移除、归还委托和共享计时器，避免每次请求创建辅助对象。</summary>
    private readonly Action<AsyncWaitLease<T>> _remove;
    private readonly Action<AsyncWaitDataSource<T>> _return;
    private readonly PeriodicTimer _timer = new(TimeSpan.FromMilliseconds(100));
    private readonly CancellationTokenSource _stopping = new();
    private readonly Task _timeoutTask;

    /// <summary>签名范围及下一个分配位置。</summary>
    private readonly int _minSign, _maxSign;
    private int _currentSign;

    /// <summary>关闭后禁止注册新的请求。</summary>
    private bool _disposed;

    /// <summary>创建共享请求登记表。</summary>
    public AsyncWaitPool(int minSign = 1, int maxSign = int.MaxValue)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(minSign, maxSign);
        _minSign = minSign;
        _maxSign = maxSign;
        _currentSign = minSign;
        _remove = Remove;
        _return = Return;
        _timeoutTask = RunTimeoutLoopAsync();
    }

    /// <summary>登记带初始数据的请求。</summary>
    public AsyncWaitLease<T> GetWaitDataAsync(T result, bool autoSign = true)
        => GetWaitDataAsync(result, 0, autoSign);

    /// <summary>先验证数据并写入自动签名，再登记请求，避免签名写入异常遗留无法释放的等待项。</summary>
    public AsyncWaitLease<T> GetWaitDataAsync(T result, int timeout, bool autoSign = true)
    {
        ArgumentNullException.ThrowIfNull(result);
        lock (_sync)
        {
            var sign = autoSign ? NextSign() : result.Sign;
            if (autoSign)
                result.Sign = sign;
            return Register(sign, result, timeout);
        }
    }

    /// <summary>登记没有初始数据的请求。</summary>
    public AsyncWaitLease<T> GetWaitDataAsync(out int sign) => GetWaitDataAsync(out sign, 0);

    /// <summary>原子分配未被占用的签名并登记超时。</summary>
    public AsyncWaitLease<T> GetWaitDataAsync(out int sign, int timeout)
    {
        lock (_sync)
        {
            sign = NextSign();
            return Register(sign, default, timeout);
        }
    }

    /// <summary>在登记锁内租用等待源并登记新租期，避免关闭与注册之间留下悬挂请求。</summary>
    private AsyncWaitLease<T> Register(int sign, T? pending, int timeout)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_waiting.ContainsKey(sign))
            throw new InvalidOperationException($"The sign '{sign}' is already in use.");
        if (!_available.TryPop(out var source))
            source = new AsyncWaitDataSource<T>(_remove, _return);
        var wait = source.Rent(sign, pending);
        _waiting.Add(sign, wait);
        if (timeout > 0)
            _timeouts.Enqueue(wait, TUtility.Runtime.TickCount64 + timeout);
        return wait;
    }

    /// <summary>源已完成清理和任务消费；关闭后的通道不再保留归还对象。</summary>
    private void Return(AsyncWaitDataSource<T> source)
    {
        lock (_sync)
        {
            if (!_disposed && _available.Count < MaxRetainedSources)
                _available.Push(source);
        }
    }

    /// <summary>在签名回绕时跳过仍在使用的值。</summary>
    private int NextSign()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var capacity = (long)_maxSign - _minSign + 1;
        if (_waiting.Count >= capacity)
            throw new InvalidOperationException("All request signatures of the current channel have been occupied.");
        do
        {
            _currentSign = _currentSign >= _maxSign ? _minSign : _currentSign + 1;
        }
        while (_waiting.ContainsKey(_currentSign));
        return _currentSign;
    }

    /// <summary>只在等待项确实接管响应时返回真。</summary>
    public bool Set(T result)
    {
        AsyncWaitLease<T> wait;
        lock (_sync)
            _waiting.TryGetValue(result.Sign, out wait);
        return wait.Set(result);
    }

    /// <summary>取得本次请求的租约副本，持有旧副本也不能操作后续租期。</summary>
    public bool TryGetDataAsync(int sign, out AsyncWaitLease<T> waitDataAsync)
    {
        lock (_sync)
            return _waiting.TryGetValue(sign, out waitDataAsync);
    }

    /// <summary>移除本次请求，不能按已回绕的签名误删新请求。</summary>
    private void Remove(AsyncWaitLease<T> wait)
    {
        lock (_sync)
        {
            if (_waiting.TryGetValue(wait.Sign, out var current) && current.Equals(wait))
                _waiting.Remove(wait.Sign);
            _timeouts.Remove(wait, out _, out _);
        }
    }

    /// <summary>超时队列保留原请求租期，即使出队后源被复用，旧超时也不能完成新请求。</summary>
    private async Task RunTimeoutLoopAsync()
    {
        try
        {
            while (await _timer.WaitForNextTickAsync(_stopping.Token).ConfigureAwait(false))
            {
                var now = TUtility.Runtime.TickCount64;
                while (true)
                {
                    AsyncWaitLease<T> wait;
                    lock (_sync)
                    {
#pragma warning disable CA2000 // 丢失范围之前释放对象
                        if (!_timeouts.TryPeek(out wait, out var expires) || expires > now)
                            break;
#pragma warning restore CA2000 // 丢失范围之前释放对象
                        _timeouts.Dequeue();
                    }
                    wait.Timeout();
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>取消当前在途请求；响应的最终释放仍由等待方负责。</summary>
    public void CancelAll()
    {
        AsyncWaitLease<T>[] pending;
        lock (_sync)
        {
            pending = _waiting.Values.ToArray();
            _waiting.Clear();
            _timeouts.Clear();
        }
        foreach (var wait in pending)
            wait.Cancel();
    }

    /// <summary>关闭登记表和计时器，唤醒等待方后由其结束响应生命周期。</summary>
    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;
            _disposed = true;
            _available.Clear();
        }
        _timer.Dispose();
        _stopping.Cancel();
        CancelAll();
        _timeoutTask.GetAwaiter().GetResult();
        _stopping.Dispose();
    }
}
