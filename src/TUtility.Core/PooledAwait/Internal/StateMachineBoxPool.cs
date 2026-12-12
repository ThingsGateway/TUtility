using System.Runtime.CompilerServices;

namespace TUtility.PooledAwait.Internal;

/// <summary>按状态机类型复用盒子，使用集合池的默认空闲上限。</summary>
internal sealed class StateMachineBoxPool<TStateMachine> : TUtility.Collections.Pool<StateMachineBox<TStateMachine>>
    where TStateMachine : IAsyncStateMachine
{
    /// <summary>没有空闲盒子时，为正在挂起的调用分配独立实例。</summary>
    protected override StateMachineBox<TStateMachine> OnCreate() => new();
}
