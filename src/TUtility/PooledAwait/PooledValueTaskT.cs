using System.Runtime.CompilerServices;

using TUtility.PooledAwait.Internal;

namespace TUtility.PooledAwait
{
    /// <summary>
    /// A ValueTask<typeparamref name="T"/> with a custom source and builder
    /// </summary>
    [AsyncMethodBuilder(typeof(MethodBuilders.PooledValueTaskMethodBuilder<>))]
    public readonly struct PooledValueTask<T> : IEquatable<PooledValueTask<T>>
    {
        /// <summary><see cref="Object.Equals(Object)"/></summary>
        public override bool Equals(object? obj) => obj is PooledValueTask<T> pvt && _source == pvt._source && _token == pvt._token;
        /// <summary>
        /// 指示当前对象是否等于同一类型的另一个对象。
        /// </summary>
        /// <param name="pvt">要比较的对象。</param>
        /// <returns>如果当前对象等于 other 参数，则为 true；否则为 false。</returns>
        public bool Equals(PooledValueTask<T> pvt) => _source == pvt._source && _token == pvt._token;
        /// <summary><see cref="Object.GetHashCode"/></summary>
        public override int GetHashCode() => (_source == null ? 0 : _source.GetHashCode()) ^ _token;
        /// <summary><see cref="Object.ToString"/></summary>
        public override string ToString() => nameof(PooledValueTask);

        private readonly PooledState<T>? _source;
        private readonly short _token;
        private readonly T _result;

        /// <summary>
        /// 初始化 PooledValueTask 结构。
        /// </summary>
        /// <param name="source">池化状态。</param>
        /// <param name="token">令牌。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal PooledValueTask(PooledState<T> source, short token)
        {
            _source = source;
            _token = token;
            _result = default!;
        }

        /// <summary>
        /// Creates a value-task with a fixed value
        /// </summary>
        /// <param name="result">结果值。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public PooledValueTask(T result)
        {
            _source = default;
            _token = default;
            _result = result;
        }

        /// <summary>
        /// Gets the instance as a value-task
        /// </summary>
        /// <returns>ValueTask 实例。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ValueTask<T> AsValueTask() => _source == null ? new ValueTask<T>(_result) : new ValueTask<T>(_source, _token);

        /// <summary>
        /// Gets the instance as a value-task
        /// </summary>
        /// <param name="task">PooledValueTask 实例。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static implicit operator ValueTask<T>(in PooledValueTask<T> task) => task.AsValueTask();

        /// <summary>
        /// Gets the awaiter for the task
        /// </summary>
        /// <returns>等待器。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
#pragma warning disable CA2012 // 正确使用 ValueTask
        public ValueTaskAwaiter<T> GetAwaiter() => AsValueTask().GetAwaiter();
#pragma warning restore CA2012 // 正确使用 ValueTask

        /// <summary>
        /// Gets the configured awaiter for the task
        /// </summary>
        /// <param name="continueOnCapturedContext">是否在捕获的上下文中继续。</param>
        /// <returns>配置的等待器。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ConfiguredValueTaskAwaitable<T> ConfigureAwait(bool continueOnCapturedContext)
            => AsValueTask().ConfigureAwait(continueOnCapturedContext);

        /// <summary>
        /// Rents a task-source that will be recycled when the task is awaited
        /// </summary>
        /// <returns>池化值任务源。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static PooledValueTaskSource<T> CreateSource() => PooledValueTaskSource<T>.Create();

        /// <summary>
        /// Indicates whether this is an invalid default instance
        /// </summary>
        public bool IsNull
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _source == null;
        }

        /// <summary>
        /// 比较两个 PooledValueTask 是否相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值相等，则为 true；否则为 false。</returns>
        public static bool operator ==(PooledValueTask<T> left, PooledValueTask<T> right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// 比较两个 PooledValueTask 是否不相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值不相等，则为 true；否则为 false。</returns>
        public static bool operator !=(PooledValueTask<T> left, PooledValueTask<T> right)
        {
            return !(left == right);
        }
    }
}
