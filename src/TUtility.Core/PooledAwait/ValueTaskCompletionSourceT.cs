using System.Runtime.CompilerServices;

using TUtility.PooledAwait.Internal;

namespace TUtility.PooledAwait
{
    /// <summary>
    /// 以值类型句柄持有任务完成源，复制句柄仍指向同一任务。
    /// </summary>
    public readonly struct ValueTaskCompletionSource<T> : IEquatable<ValueTaskCompletionSource<T>>
    {
        /// <summary><see cref="Object.Equals(Object)"/></summary>
        public override bool Equals(object? obj) => obj is ValueTaskCompletionSource<T> other && _state == other._state;
        /// <summary>
        /// 指示当前对象是否等于同一类型的另一个对象。
        /// </summary>
        /// <param name="other">要比较的对象。</param>
        /// <returns>如果当前对象等于 other 参数，则为 true；否则为 false。</returns>
        public bool Equals(ValueTaskCompletionSource<T> other) => _state == other._state;
        /// <summary><see cref="Object.GetHashCode"/></summary>
        public override int GetHashCode() => _state == null ? 0 : _state.GetHashCode();
        /// <summary><see cref="Object.ToString"/></summary>
        public override string ToString() => "ValueTaskCompletionSource";

        /// <summary>完成源由所有句柄副本共享，默认句柄没有完成源。</summary>
        private readonly TaskCompletionSource<T>? _state;

        /// <summary>
        /// 初始化 ValueTaskCompletionSource 结构。
        /// </summary>
        /// <param name="state">状态对象。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private ValueTaskCompletionSource(TaskCompletionSource<T> state) => _state = state;

        /// <summary>
        /// Gets the instance as a task
        /// </summary>
        public Task<T> Task
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _state!.Task;
        }

        /// <summary>
        /// Indicates whether this is an invalid default instance
        /// </summary>
        public bool IsNull
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _state == null;
        }

        /// <summary>
        /// Create an instance pointing to a new task
        /// </summary>
        /// <returns>ValueTaskCompletionSource 实例。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ValueTaskCompletionSource<T> Create()
        {
            Counters.TaskAllocated.Increment();
            return new ValueTaskCompletionSource<T>(new TaskCompletionSource<T>(
#if !NETSTANDARD1_3
                TaskCreationOptions.RunContinuationsAsynchronously
#else
                TaskCreationOptions.None
#endif
                ));
        }

        /// <summary>
        /// Set the outcome of the operation
        /// </summary>
        /// <param name="exception">异常。</param>
        /// <returns>如果设置成功，则为 true；否则为 false。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySetException(Exception exception)
        {
            return _state != null && _state.TrySetException(exception);
        }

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
        /// Set the outcome of the operation
        /// </summary>
        /// <param name="cancellationToken">取消令牌。</param>
        /// <returns>如果设置成功，则为 true；否则为 false。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySetCanceled(CancellationToken cancellationToken = default)
        {
            return _state != null && _state.TrySetCanceled(
#if !NET45
                cancellationToken
#endif
                );
        }

        /// <summary>将异步方法抛出的取消异常和令牌一并交给已发出的任务。</summary>
        internal bool TrySetCanceled(OperationCanceledException exception) =>
            _state != null && TaskUtils.TrySetCanceled(_state, exception);

        /// <summary>
        /// Set the result of the operation
        /// </summary>
        /// <param name="cancellationToken">取消令牌。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetCanceled(CancellationToken cancellationToken = default)
        {
            if (!TrySetCanceled(cancellationToken)) PooledAwaitThrowHelper.ThrowInvalidOperationException();
        }

        /// <summary>
        /// Set the outcome of the operation
        /// </summary>
        /// <param name="value">结果值。</param>
        /// <returns>如果设置成功，则为 true；否则为 false。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySetResult(T value)
        {
            return _state != null && _state.TrySetResult(value);
        }

        /// <summary>
        /// Set the result of the operation
        /// </summary>
        /// <param name="value">结果值。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetResult(T value)
        {
            if (!TrySetResult(value)) PooledAwaitThrowHelper.ThrowInvalidOperationException();
        }

#if !NETSTANDARD1_3
        /// <summary>
        /// 比较两个 ValueTaskCompletionSource 是否相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值相等，则为 true；否则为 false。</returns>
        public static bool operator ==(ValueTaskCompletionSource<T> left, ValueTaskCompletionSource<T> right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// 比较两个 ValueTaskCompletionSource 是否不相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值不相等，则为 true；否则为 false。</returns>
        public static bool operator !=(ValueTaskCompletionSource<T> left, ValueTaskCompletionSource<T> right)
        {
            return !(left == right);
        }
#endif
    }
}
