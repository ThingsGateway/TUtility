using System.Runtime.CompilerServices;

namespace TUtility.PooledAwait.Internal;

/// <summary>按状态机类型复用盒子，空闲容量随同时挂起的请求数增长。</summary>
internal sealed class StateMachineBoxPool<TStateMachine>
    where TStateMachine : IAsyncStateMachine
{
    /// <summary>连续挂起时优先取回刚归还的盒子，省去访问共享栈的锁。</summary>
    private StateMachineBox<TStateMachine>? _current;

    /// <summary>批量归还的其余盒子按需入栈，随对象池的二代 GC 清理周期释放空闲实例。</summary>
    private readonly ObjectPool<StateMachineBox<TStateMachine>> _spares = new(useGcClear: true);

    /// <summary>原子取走热槽中的盒子，热槽和空闲栈都为空时才创建实例。</summary>
    internal StateMachineBox<TStateMachine> Get() =>
        Interlocked.Exchange(ref _current, null) ?? _spares.TryGet() ?? new StateMachineBox<TStateMachine>();

    /// <summary>只将已清理的盒子发布到一个位置，允许其他线程立即租用。</summary>
    internal bool Return(StateMachineBox<TStateMachine> box) =>
        Interlocked.CompareExchange(ref _current, box, null) is null || _spares.TryPut(box);
}
