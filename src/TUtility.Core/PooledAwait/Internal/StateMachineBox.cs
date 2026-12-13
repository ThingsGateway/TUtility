using System.Runtime.CompilerServices;

namespace TUtility.PooledAwait.Internal
{
    /// <summary>复用挂起状态机，并为每次续接独立保存请求执行上下文。</summary>
    internal sealed class StateMachineBox<TStateMachine>
#if NETCOREAPP3_0_OR_GREATER || PLAT_THREADPOOLWORKITEM
        : IThreadPoolWorkItem
#endif
            where TStateMachine : IAsyncStateMachine
    {
        /// <summary>续接执行与注册失败清理只能由一方取得状态机。</summary>
        private const int ContinuationClaimed = 1;
        /// <summary>注册已结束或续接已取走状态机，两个条件都满足后才可归还盒子。</summary>
        private const int OneOwnerReleased = 2;
        /// <summary>相同状态机类型的挂起点共享空闲盒子及其续接委托。</summary>
        private static readonly StateMachineBoxPool<TStateMachine> s_pool = new();
        /// <summary>当前挂起点的执行权和归还进度，在独占租用时重置。</summary>
        private int _ownership;
        private readonly Action _execute;
        private TStateMachine _stateMachine;
        /// <summary>当前挂起点的身份与其他异步局部状态，归还池前必须清除。</summary>
        private ExecutionContext? _executionContext;
        /// <summary>在捕获的上下文内执行状态机，避免每次续接创建委托或装箱状态机。</summary>
        private static readonly ContextCallback s_RunStateMachine = static state =>
            ((StateMachineBox<TStateMachine>)state!).Resume();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal StateMachineBox()
        {
            _stateMachine = default!;
            _execute = Execute;
            Counters.StateMachineBoxAllocated.Increment();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static StateMachineBox<TStateMachine> Create(ref TStateMachine stateMachine)
        {
            var box = s_pool.Get();
            box._ownership = 0;
            box._stateMachine = stateMachine;
            box._executionContext = ExecutionContext.Capture();
            return box;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AwaitOnCompleted<TAwaiter>(
            ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : INotifyCompletion
        {
            var box = Create(ref stateMachine);
            try
            {
                if (typeof(TAwaiter) == typeof(YieldAwaitable.YieldAwaiter))
                    Yield(box, true);
                else
                    awaiter.OnCompleted(box._execute);
            }
            catch
            {
                if (box.TryAbandon()) throw;
            }
            box.Release();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static void AwaitUnsafeOnCompleted<TAwaiter>(
            ref TAwaiter awaiter, ref TStateMachine stateMachine)
            where TAwaiter : ICriticalNotifyCompletion
        {
            var box = Create(ref stateMachine);
            try
            {
                if (typeof(TAwaiter) == typeof(YieldAwaitable.YieldAwaiter))
                    Yield(box, false);
                else
                    awaiter.UnsafeOnCompleted(box._execute);
            }
            catch
            {
                if (box.TryAbandon()) throw;
            }
            box.Release();
        }

        private static void Yield(StateMachineBox<TStateMachine> box, bool flowContext)
        {
            // heavily inspired by YieldAwaitable.QueueContinuation

            var syncContext = SynchronizationContext.Current;
            if (syncContext != null && syncContext.GetType() != typeof(SynchronizationContext))
            {
                syncContext.Post(s_SendOrPostCallback, box);
            }
            else
            {
                var taskScheduler = TaskScheduler.Current;
                if (!ReferenceEquals(taskScheduler, TaskScheduler.Default))
                {
                    Task.Factory.StartNew(box._execute, default, TaskCreationOptions.PreferFairness, taskScheduler);
                }
                else if (flowContext)
                {
                    ThreadPool.QueueUserWorkItem(s_WaitCallback, box);
                }
                else
                {
#if NETCOREAPP3_0_OR_GREATER || PLAT_THREADPOOLWORKITEM
                    ThreadPool.UnsafeQueueUserWorkItem(box, false);
#elif NETSTANDARD1_3
                    ThreadPool.QueueUserWorkItem(s_WaitCallback, box);
#else
                    ThreadPool.UnsafeQueueUserWorkItem(s_WaitCallback, box);
#endif
                }
            }
        }

        static readonly SendOrPostCallback s_SendOrPostCallback = state => ((StateMachineBox<TStateMachine>?)state)?.Execute();
        static readonly WaitCallback s_WaitCallback = state => ((StateMachineBox<TStateMachine>?)state)?.Execute();

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Execute()
        {
            if (!TryClaimContinuation()) return;
            if (_executionContext is { } context)
                ExecutionContext.Run(context, s_RunStateMachine, this);
            else
                Resume();
        }

        /// <summary>在当前上下文中取走状态机。释放后盒子可能被下一次挂起立即复用，只能推进局部副本。</summary>
        private void Resume()
        {
            var stateMachine = _stateMachine;
            Clear();
            Release();
            stateMachine.MoveNext();
        }

        /// <summary>在注册抛错和续接开始执行之间确定唯一的状态机拥有者。</summary>
        private bool TryClaimContinuation() =>
            (Interlocked.Or(ref _ownership, ContinuationClaimed) & ContinuationClaimed) == 0;

        /// <summary>注册先失败时清除请求引用。等待器仍可能持有回调，该盒子由 GC 回收。</summary>
        private bool TryAbandon()
        {
            if (!TryClaimContinuation()) return false;
            Clear();
            return true;
        }

        /// <summary>解除当前租用对状态机局部变量与执行上下文的引用。</summary>
        private void Clear()
        {
            _stateMachine = default!;
            _executionContext = null;
        }

        /// <summary>注册方和取走状态机的续接各释放一次，防止同步续接在注册返回前归还盒子。</summary>
        private void Release()
        {
            if ((Interlocked.Or(ref _ownership, OneOwnerReleased) & OneOwnerReleased) != 0 && s_pool.Return(this))
                Counters.StateMachineBoxRecycled.Increment();
        }
    }
}
