

namespace TUtility;

/// <summary>
/// 每秒计数器。使用滑动窗口计算每秒计数。
/// </summary>
public class PerSecondCounter
{
    private readonly int _windowSize;
    private readonly long[] _slots;
    private int _currentIndex;
    private long _lastTickSeconds;
    private long _maxValue;
    private readonly object _tickLock = new();

    /// <summary>
    /// 初始化每秒计数器。
    /// </summary>
    /// <param name="windowSize">窗口大小。</param>
    public PerSecondCounter(int windowSize = 5)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowSize);
        _windowSize = windowSize;
        _slots = new long[_windowSize];
        _currentIndex = 0;
        _lastTickSeconds = GetCurrentSeconds();
        _maxValue = 0;
    }

    /// <summary>
    /// 增加计数。
    /// </summary>
    public void Increment()
    {
        TickIfNeeded();
        int idx = _currentIndex;
        var newValue = Interlocked.Increment(ref _slots[idx]);
        UpdateMax(newValue);
    }

    /// <summary>当前秒计数</summary>
    public long LastSecondCount
    {
        get
        {
            TickIfNeeded();
            return Interlocked.Read(ref _slots[_currentIndex]);
        }
    }

    /// <summary>最大每秒计数</summary>
    public long MaxPerSecondCount
    {
        get
        {
            TickIfNeeded();
            return Interlocked.Read(ref _maxValue);
        }
    }

    /// <summary>
    /// 获取总计数。
    /// </summary>
    /// <returns>总计数。</returns>
    public long GetTotalCount()
    {
        TickIfNeeded();
        long sum = 0;
        for (int i = 0; i < _windowSize; i++)
        {
            sum += Interlocked.Read(ref _slots[i]);
        }
        return sum;
    }

    private void UpdateMax(long newValue)
    {
        long currentMax;
        do
        {
            currentMax = Interlocked.Read(ref _maxValue);
            if (newValue <= currentMax) return;
        } while (Interlocked.CompareExchange(ref _maxValue, newValue, currentMax) != currentMax);
    }

    private void TickIfNeeded()
    {
        lock (_tickLock)
        {
            long nowSeconds = GetCurrentSeconds();
            long delta = nowSeconds - Interlocked.Read(ref _lastTickSeconds);
            if (delta <= 0) return;

            for (long i = 0; i < delta; i++)
            {
                int nextIndex = (_currentIndex + 1) % _windowSize;
                Interlocked.Exchange(ref _slots[nextIndex], 0);
                _currentIndex = nextIndex;
            }

            Interlocked.Exchange(ref _lastTickSeconds, nowSeconds);

            RecalculateMax();
        }
    }

    private void RecalculateMax()
    {
        long max = 0;
        for (int i = 0; i < _windowSize; i++)
        {
            var val = Interlocked.Read(ref _slots[i]);
            if (val > max) max = val;
        }
        Interlocked.Exchange(ref _maxValue, max);
    }

    private static long GetCurrentSeconds() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
}
