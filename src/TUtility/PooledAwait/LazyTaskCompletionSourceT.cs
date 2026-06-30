using System.Runtime.CompilerServices;

using TUtility.PooledAwait.Internal;

namespace TUtility.PooledAwait
{
    /// <summary>
    /// Like a ValueTaskCompletionSource<typeparamref name="T"/>, but the actual task will only become allocated
    /// if the .Task is consumed; this is useful for APIs where the consumer *may* consume a task
    /// </summary>
    public readonly struct LazyTaskCompletionSource<T> : IDisposable, IEquatable<LazyTaskCompletionSource<T>>
    {
        /// <summary><see cref="Object.Equals(Object)"/></summary>
        public override bool Equals(object? obj) => obj is LazyTaskCompletionSource<T> ltcs && _state == ltcs._state && _token == ltcs._token;
        /// <summary>
        /// 指示当前对象是否等于同一类型的另一个对象。
        /// </summary>
        /// <param name="ltcs">要比较的对象。</param>
        /// <returns>如果当前对象等于 other 参数，则为 true；否则为 false。</returns>
        public bool Equals(LazyTaskCompletionSource<T> ltcs) => _state == ltcs._state && _token == ltcs._token;
        /// <summary><see cref="Object.GetHashCode"/></summary>
        public override int GetHashCode() => (_state == null ? 0 : _state.GetHashCode()) ^ _token;
        /// <summary><see cref="Object.ToString"/></summary>
        public override string ToString() => nameof(LazyTaskCompletionSource);

        private readonly LazyTaskState<T> _state;
        private readonly short _token;

        /// <summary>
        /// Gets the task associated with this instance
        /// </summary>
        public Task<T> Task => (Task<T>)(_state?.GetTask(_token) ?? PooledAwaitThrowHelper.ThrowInvalidOperationException<Task<T>>());

        /// <summary>
        /// 初始化 LazyTaskCompletionSource 结构。
        /// </summary>
        /// <param name="state">延迟任务状态。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private LazyTaskCompletionSource(LazyTaskState<T> state)
        {
            _state = state;
            _token = state.Version;
        }

        /// <summary>
        /// Create a new instance; this instance should be disposed when it is known to be unwanted
        /// </summary>
        /// <returns>LazyTaskCompletionSource 实例。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static LazyTaskCompletionSource<T> Create()
            => new LazyTaskCompletionSource<T>(LazyTaskState<T>.Create());

        /// <summary>
        /// Create a new instance; this instance will never by recycled
        /// </summary>
        /// <param name="value">值。</param>
        /// <returns>LazyTaskCompletionSource 实例。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static LazyTaskCompletionSource<T> CreateConstant(T value)
            => new LazyTaskCompletionSource<T>(LazyTaskState<T>.CreateConstant(value));


        private static LazyTaskCompletionSource<T> _canceled;

        /// <summary>
        /// A global LazyTaskCompletionSource that represents a cancelled operation
        /// </summary>
        public static LazyTaskCompletionSource<T> CanceledTask
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _canceled.IsValid ? _canceled : _canceled = new LazyTaskCompletionSource<T>(LazyTaskState<T>.CreateCanceled());
        }

        /// <summary>
        /// Set the result of the operation
        /// </summary>
        /// <param name="result">结果值。</param>
        /// <returns>如果设置成功，则为 true；否则为 false。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySetResult(T result) => _state?.TrySetResult(_token, result) == true;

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
        /// <param name="cancellationToken">取消令牌。</param>
        /// <returns>如果设置成功，则为 true；否则为 false。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySetCanceled(CancellationToken cancellationToken = default)
            => _state?.TrySetCanceled(_token, cancellationToken) == true;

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
        /// Set the result of the operation
        /// </summary>
        /// <param name="exception">异常。</param>
        /// <returns>如果设置成功，则为 true；否则为 false。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySetException(Exception exception) => _state?.TrySetException(_token, exception) == true;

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
        /// Release all resources associated with this operation
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() => _state?.Recycle(_token);

        /// <summary>
        /// 是否有效。
        /// </summary>
        internal bool IsValid => _state?.IsValid(_token) == true;
        /// <summary>
        /// 是否有源。
        /// </summary>
        internal bool HasSource => _state?.HasSource == true;
        /// <summary>
        /// 是否有任务。
        /// </summary>
        internal bool HasTask => _state?.HasTask == true;

        /// <summary>
        /// Indicates whether this is an invalid default instance
        /// </summary>
        public bool IsNull
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _state == null;
        }

        /// <summary>
        /// 比较两个 LazyTaskCompletionSource 是否相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值相等，则为 true；否则为 false。</returns>
        public static bool operator ==(LazyTaskCompletionSource<T> left, LazyTaskCompletionSource<T> right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// 比较两个 LazyTaskCompletionSource 是否不相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值不相等，则为 true；否则为 false。</returns>
        public static bool operator !=(LazyTaskCompletionSource<T> left, LazyTaskCompletionSource<T> right)
        {
            return !(left == right);
        }
    }
}
