using System.Runtime.CompilerServices;

namespace TUtility.PooledAwait
{
    /// <summary>Provides an awaitable context for switching into a target environment.</summary>
    public readonly struct ConfiguredYieldAwaitable : IEquatable<ConfiguredYieldAwaitable>
    {
        /// <summary><see cref="Object.Equals(Object)"/></summary>
        public override bool Equals(object? obj) => obj is ConfiguredYieldAwaitable other && other._continueOnCapturedContext == _continueOnCapturedContext;
        /// <summary>
        /// 指示当前对象是否等于同一类型的另一个对象。
        /// </summary>
        /// <param name="other">要比较的对象。</param>
        /// <returns>如果当前对象等于 other 参数，则为 true；否则为 false。</returns>
        public bool Equals(ConfiguredYieldAwaitable other) => other._continueOnCapturedContext == _continueOnCapturedContext;
        /// <summary><see cref="Object.GetHashCode"/></summary>
        public override int GetHashCode() => _continueOnCapturedContext ? 1 : 0;
        /// <summary><see cref="Object.ToString"/></summary>
        public override string ToString() => nameof(ConfiguredYieldAwaitable);

        private readonly bool _continueOnCapturedContext;

        /// <summary>
        /// 初始化 ConfiguredYieldAwaitable 结构。
        /// </summary>
        /// <param name="continueOnCapturedContext">是否在捕获的上下文中继续。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ConfiguredYieldAwaitable(bool continueOnCapturedContext)
            => _continueOnCapturedContext = continueOnCapturedContext;

        /// <summary>Gets an awaiter for this <see cref="ConfiguredYieldAwaitable"/>.</summary>
        /// <returns>等待器。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ConfiguredYieldAwaiter GetAwaiter()
            => new ConfiguredYieldAwaiter(_continueOnCapturedContext);

        /// <summary>Provides an awaitable context for switching into a target environment.</summary>
        public readonly struct ConfiguredYieldAwaiter : ICriticalNotifyCompletion, INotifyCompletion, IEquatable<ConfiguredYieldAwaitable>
        {
            /// <summary><see cref="Object.Equals(Object)"/></summary>
            public override bool Equals(object? obj) => obj is ConfiguredYieldAwaiter other && other._continueOnCapturedContext == _continueOnCapturedContext;
            /// <summary>
            /// 指示当前对象是否等于同一类型的另一个对象。
            /// </summary>
            /// <param name="other">要比较的对象。</param>
            /// <returns>如果当前对象等于 other 参数，则为 true；否则为 false。</returns>
            public bool Equals(ConfiguredYieldAwaitable other) => other._continueOnCapturedContext == _continueOnCapturedContext;
            /// <summary><see cref="Object.GetHashCode"/></summary>
            public override int GetHashCode() => _continueOnCapturedContext ? 1 : 0;
            /// <summary><see cref="Object.ToString"/></summary>
            public override string ToString() => nameof(ConfiguredYieldAwaiter);

            private readonly bool _continueOnCapturedContext;

            /// <summary>
            /// 初始化 ConfiguredYieldAwaiter 结构。
            /// </summary>
            /// <param name="continueOnCapturedContext">是否在捕获的上下文中继续。</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            internal ConfiguredYieldAwaiter(bool continueOnCapturedContext)
                => _continueOnCapturedContext = continueOnCapturedContext;

            /// <summary>Gets whether a yield is not required.</summary>
            public bool IsCompleted
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => false;
            }

            /// <summary>Ends the await operation.</summary>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void GetResult() { }

            /// <summary>Posts the <paramref name="continuation"/> back to the current context.</summary>
            /// <param name="continuation">延续操作。</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void OnCompleted(Action continuation)
            {
                if (_continueOnCapturedContext) YieldFlowContext(continuation, true);
                else YieldNoContext(continuation, true);
            }

            /// <summary>Posts the <paramref name="continuation"/> back to the current context.</summary>
            /// <param name="continuation">延续操作。</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void UnsafeOnCompleted(Action continuation)
            {
                if (_continueOnCapturedContext) YieldFlowContext(continuation, false);
                else YieldNoContext(continuation, false);
            }

            private static readonly WaitCallback s_waitCallbackRunAction = state => ((Action?)state)?.Invoke();

#if PLAT_THREADPOOLWORKITEM
            /// <summary>
            /// 延续工作项。
            /// </summary>
            private sealed class ContinuationWorkItem : IThreadPoolWorkItem
            {
                private Action? _continuation;

                /// <summary>
                /// 初始化 ContinuationWorkItem 类。
                /// </summary>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private ContinuationWorkItem() => Internal.Counters.ItemBoxAllocated.Increment();

                /// <summary>
                /// 创建 ContinuationWorkItem 实例。
                /// </summary>
                /// <param name="continuation">延续操作。</param>
                /// <returns>ContinuationWorkItem 实例。</returns>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                public static ContinuationWorkItem Create(Action continuation)
                {
                    var box = Pool<ContinuationWorkItem>.TryGet() ?? new ContinuationWorkItem();
                    box._continuation = continuation;
                    return box;
                }

                /// <summary>
                /// 执行工作项。
                /// </summary>
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                void IThreadPoolWorkItem.Execute()
                {
                    var callback = _continuation;
                    _continuation = null;
                    Pool<ContinuationWorkItem>.TryPut(this);
                    callback?.Invoke();
                }
            }
#endif
            /// <summary>
            /// 在流上下文中让出。
            /// </summary>
            /// <param name="continuation">延续操作。</param>
            /// <param name="flowContext">是否流动上下文。</param>
            [MethodImpl(MethodImplOptions.NoInlining)] // no-one ever calls ConfigureAwait(true)!
            private static void YieldFlowContext(Action continuation, bool flowContext)
            {
                var awaiter = default(YieldAwaitable.YieldAwaiter);
                if (flowContext) awaiter.OnCompleted(continuation);
                else awaiter.UnsafeOnCompleted(continuation);
            }

            /// <summary>
            /// 在无上下文中让出。
            /// </summary>
            /// <param name="continuation">延续操作。</param>
            /// <param name="flowContext">是否流动上下文。</param>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static void YieldNoContext(Action continuation, bool flowContext)
            {
                if (flowContext)
                {
                    ThreadPool.QueueUserWorkItem(s_waitCallbackRunAction, continuation);
                }
                else
                {
#if PLAT_THREADPOOLWORKITEM
                    ThreadPool.UnsafeQueueUserWorkItem(ContinuationWorkItem.Create(continuation), false);
#elif NETSTANDARD1_3
                    ThreadPool.QueueUserWorkItem(s_waitCallbackRunAction, continuation);
#else
                    ThreadPool.UnsafeQueueUserWorkItem(s_waitCallbackRunAction, continuation);
#endif
                }
            }

            /// <summary>
            /// 比较两个 ConfiguredYieldAwaiter 是否相等。
            /// </summary>
            /// <param name="left">左操作数。</param>
            /// <param name="right">右操作数。</param>
            /// <returns>如果两个值相等，则为 true；否则为 false。</returns>
            public static bool operator ==(ConfiguredYieldAwaiter left, ConfiguredYieldAwaiter right)
            {
                return left.Equals(right);
            }

            /// <summary>
            /// 比较两个 ConfiguredYieldAwaiter 是否不相等。
            /// </summary>
            /// <param name="left">左操作数。</param>
            /// <param name="right">右操作数。</param>
            /// <returns>如果两个值不相等，则为 true；否则为 false。</returns>
            public static bool operator !=(ConfiguredYieldAwaiter left, ConfiguredYieldAwaiter right)
            {
                return !(left == right);
            }
        }

        /// <summary>
        /// 比较两个 ConfiguredYieldAwaitable 是否相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值相等，则为 true；否则为 false。</returns>
        public static bool operator ==(ConfiguredYieldAwaitable left, ConfiguredYieldAwaitable right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// 比较两个 ConfiguredYieldAwaitable 是否不相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值不相等，则为 true；否则为 false。</returns>
        public static bool operator !=(ConfiguredYieldAwaitable left, ConfiguredYieldAwaitable right)
        {
            return !(left == right);
        }
    }
}
