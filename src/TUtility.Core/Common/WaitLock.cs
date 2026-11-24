

namespace TUtility;

/// <summary>
/// WaitLock，使用轻量级SemaphoreSlim锁
/// </summary>
public sealed class WaitLock : IDisposable
{
    private readonly SemaphoreSlim _waiterLock;
    private readonly string _name;
    /// <summary>
    /// 构造方法
    /// </summary>
    /// <param name="name">名称</param>
    /// <param name="maxCount">最大并发数</param>
    /// <param name="initialZeroState">初始无信号量</param>
    public WaitLock(string name = nameof(WaitLock), int maxCount = 1, bool initialZeroState = false)
    {
        _name = name;
        if (initialZeroState)
            _waiterLock = new SemaphoreSlim(0, maxCount);
        else
            _waiterLock = new SemaphoreSlim(maxCount, maxCount);

        MaxCount = maxCount;
    }

    /// <summary>
    /// 最大并发数
    /// </summary>
    public int MaxCount { get; }

    /// <inheritdoc/>
    ~WaitLock()
    {
        Dispose();
    }

    /// <summary>是否已等待</summary>
    public bool Waited => _waiterLock.CurrentCount == 0;

    /// <summary>当前计数</summary>
    public int CurrentCount => _waiterLock.CurrentCount;
    /// <summary>是否正在等待</summary>
    public bool Waiting => _waiterLock.CurrentCount < MaxCount;

    /// <summary>
    /// 离开锁
    /// </summary>
    public void Release()
    {
        if (DisposedValue) return;
        //if (Waiting)
        {
            try
            {
                _waiterLock.Release();
            }
            catch (SemaphoreFullException)
            {
                //XTrace.WriteException(new Exception($"WaitLock {_name} 释放失败，当前信号量无需释放"));
            }
        }
    }

    /// <summary>
    /// 进入锁
    /// </summary>
    public void Wait(CancellationToken cancellationToken = default)
    {
        _waiterLock.Wait(cancellationToken);
    }

    /// <summary>
    /// 进入锁
    /// </summary>
    public bool Wait(int millisecondsTimeout, CancellationToken cancellationToken = default)
    {
        return _waiterLock.Wait(millisecondsTimeout, cancellationToken);
    }

    /// <summary>
    /// 进入锁
    /// </summary>
    public Task WaitAsync(CancellationToken cancellationToken = default)
    {
        return _waiterLock.WaitAsync(Timeout.Infinite, cancellationToken);
    }

    /// <summary>
    /// 进入锁
    /// </summary>
    public Task<bool> WaitAsync(int millisecondsTimeout, CancellationToken cancellationToken = default)
    {
        return _waiterLock.WaitAsync(millisecondsTimeout, cancellationToken);
    }

    bool DisposedValue;
    /// <summary>
    /// 释放资源。
    /// </summary>
    public void Dispose()
    {
        DisposedValue = true;
        _waiterLock?.Dispose();
        GC.SuppressFinalize(this);
    }
}
