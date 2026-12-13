using System.Buffers;
using TouchSocket.Core;

namespace TUtility;

/// <summary>同类型通道共享一次性定时器。只强引用仍有有效期限的池，最后一项离开后停止重排。</summary>
internal static class DeadlineHub<T> where T : class, IWaitHandle
{
    /// <summary>该锁只保护列表和调度状态。任何进入池锁的操作均在快照完成后执行。</summary>
    private static readonly Lock Gate = new();
    /// <summary>每个池最多一个位置。交换尾项实现常数时间移除，不在列表里保留空闲通道。</summary>
    private static readonly List<AsyncWaitPool<T>> Active = new();
    /// <summary>按 100 毫秒周期检查活动池，不为每个请求创建计时器。</summary>
    private const int PeriodMs = 100;
    /// <summary>一次性计时器空闲时停止，下一批请求用同一实例重新排期，避免反复创建调度对象。</summary>
    private static readonly Timer Timer = CreateTimer();
    /// <summary>从排入计时到整个回调完成都保持为真，确保同一组回调不重入。</summary>
    private static bool _scheduled;

    /// <summary>创建时暂时阻止执行上下文传播，避免共享定时器长期持有首个请求的业务数据。</summary>
    private static Timer CreateTimer()
    {
        using var flow = ExecutionContext.SuppressFlow();
        return new Timer(static _ => Tick(), null, Timeout.Infinite, Timeout.Infinite);
    }

    /// <summary>第一个带期限的请求进入池，首次登记时启动检查。</summary>
    internal static void Attach(AsyncWaitPool<T> pool)
    {
        lock (Gate)
        {
            pool.TimerIndex = Active.Count;
            Active.Add(pool);
            if (_scheduled) return;
            _scheduled = true;
            Timer.Change(PeriodMs, Timeout.Infinite);
        }
    }

    /// <summary>当前池已无须超时检查，用末项补齐槽位，并清除末尾的强引用。</summary>
    internal static void Detach(AsyncWaitPool<T> pool)
    {
        lock (Gate)
        {
            int index = pool.TimerIndex;
            var last = Active[^1];
            Active[index] = last;
            last.TimerIndex = index;
            Active.RemoveAt(Active.Count - 1);
            pool.TimerIndex = -1;
        }
    }

    /// <summary>锁内只拷贝活跃池，逐池检查和唤醒都在全局锁外完成。</summary>
    private static void Tick()
    {
        AsyncWaitPool<T>[] snapshot;
        int count;
        lock (Gate)
        {
            count = Active.Count;
            if (count == 0)
            {
                _scheduled = false;
                return;
            }
            snapshot = ArrayPool<AsyncWaitPool<T>>.Shared.Rent(count);
            Active.CopyTo(snapshot);
        }
        long now = Runtime.TickCount64;
        try
        {
            for (int i = 0; i < count; i++) snapshot[i].Expire(now);
        }
        finally
        {
            ArrayPool<AsyncWaitPool<T>>.Shared.Return(snapshot, clearArray: true);
            lock (Gate)
            {
                _scheduled = Active.Count != 0;
                if (_scheduled)
                {
                    long elapsed = Runtime.TickCount64 - now;
                    Timer.Change((int)Math.Max(1L, PeriodMs - elapsed), Timeout.Infinite);
                }
            }
        }
    }
}