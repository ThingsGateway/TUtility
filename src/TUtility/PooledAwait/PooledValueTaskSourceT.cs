using System.Runtime.CompilerServices;

using TUtility.PooledAwait.Internal;

namespace TUtility.PooledAwait
{
    /// <summary>
    /// A task-source that automatically recycles when the task is awaited
    /// </summary>
    public readonly struct PooledValueTaskSource<T> : IEquatable<PooledValueTaskSource<T>>
    {
        /// <summary><see cref="Object.Equals(Object)"/></summary>
        public override bool Equals(object? obj) => obj is PooledValueTaskSource<T> pvt && _token == pvt._token &&
            (_source != null ? _source == pvt._source : (pvt._source == null && EqualityComparer<T>.Default.Equals(_value, pvt._value)));
        /// <summary>
        /// 指示当前对象是否等于同一类型的另一个对象。
        /// </summary>
        /// <param name="pvt">要比较的对象。</param>
        /// <returns>如果当前对象等于 other 参数，则为 true；否则为 false。</returns>
        public bool Equals(PooledValueTaskSource<T> pvt) => _token == pvt._token &&
            (_source != null ? _source == pvt._source : (pvt._source == null && EqualityComparer<T>.Default.Equals(_value, pvt._value)));
        /// <summary><see cref="Object.GetHashCode"/></summary>
        public override int GetHashCode() => (_source == null ? EqualityComparer<T>.Default.GetHashCode(_value!) : _source.GetHashCode()) ^ _token;
        /// <summary><see cref="Object.ToString"/></summary>
        public override string ToString() => nameof(PooledValueTaskSource);

        /// <summary>
        /// Gets the task that corresponds to this instance; it can only be awaited once
        /// </summary>
        public ValueTask<T> Task
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _source == null ? new ValueTask<T>(_value) : new ValueTask<T>(_source, _token);
        }

        /// <summary>
        /// Indicates whether this instance is well-defined against a value task instance
        /// </summary>
        public bool HasTask
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _source != null;
        }

        /// <summary>
        /// 获取池化任务。
        /// </summary>
        internal PooledValueTask<T> PooledTask
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _source == null ? new PooledValueTask<T>(_value) : new PooledValueTask<T>(_source, _token);
        }

        /// <summary>
        /// Rents a task-source that will be recycled when the task is awaited
        /// </summary>
        /// <returns>池化值任务源。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static PooledValueTaskSource<T> Create()
        {
            var source = PooledState<T>.Create(out var token);
            return new PooledValueTaskSource<T>(source, token);
        }

        private readonly PooledState<T>? _source;
        private readonly short _token;

        private readonly T _value;

        /// <summary>
        /// 初始化 PooledValueTaskSource 结构。
        /// </summary>
        /// <param name="source">池化状态。</param>
        /// <param name="token">令牌。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal PooledValueTaskSource(PooledState<T> source, short token)
        {
            _source = source;
            _token = token;
            _value = default!;
        }

        /// <summary>
        /// Create a new PooledValueTaskSource that will yield a constant value without ever renting/recycling any background state
        /// </summary>
        /// <param name="value">值。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public PooledValueTaskSource(T value)
        {
            _source = null;
            _token = default;
            _value = value;
        }

        /// <summary>
        /// Test whether the source is valid
        /// </summary>
        public bool IsValid
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _source?.IsValid(_token) == true;
        }

        /// <summary>
        /// Set the result of the operation
        /// </summary>
        /// <param name="result">结果值。</param>
        /// <returns>如果设置成功，则为 true；否则为 false。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySetResult(T result) => _source?.TrySetResult(result, _token) == true;

        /// <summary>
        /// Set the result of the operation
        /// </summary>
        /// <param name="result">结果值。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetResult(T result)
        {
            if (!TrySetResult(result)) PooledAwaitThrowHelper.ThrowInvalidOperationException();
        }

        /// <summary>
        /// Set the result of the operation
        /// </summary>
        /// <param name="error">异常。</param>
        /// <returns>如果设置成功，则为 true；否则为 false。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySetException(Exception error) => _source?.TrySetException(error, _token) == true;

        /// <summary>
        /// Set the result of the operation
        /// </summary>
        /// <param name="exception">异常。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetException(Exception exception)
        {
            if (!TrySetException(exception)) PooledAwaitThrowHelper.ThrowInvalidOperationException();
        }

        /// <summary>
        /// Set the result of the operation
        /// </summary>
        /// <returns>如果设置成功，则为 true；否则为 false。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySetCanceled() => _source?.TrySetCanceled(_token) == true;

        /// <summary>
        /// Set the result of the operation
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetCanceled()
        {
            if (!TrySetCanceled()) PooledAwaitThrowHelper.ThrowInvalidOperationException();
        }

        /// <summary>
        /// Indicates whether this is an invalid default instance
        /// </summary>
        public bool IsNull
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _source == null;
        }

        /// <summary>
        /// 比较两个 PooledValueTaskSource 是否相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值相等，则为 true；否则为 false。</returns>
        public static bool operator ==(PooledValueTaskSource<T> left, PooledValueTaskSource<T> right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// 比较两个 PooledValueTaskSource 是否不相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值不相等，则为 true；否则为 false。</returns>
        public static bool operator !=(PooledValueTaskSource<T> left, PooledValueTaskSource<T> right)
        {
            return !(left == right);
        }
    }
}
