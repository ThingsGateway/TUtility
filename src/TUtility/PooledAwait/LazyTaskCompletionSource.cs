using System.Runtime.CompilerServices;

using TUtility.PooledAwait.Internal;

namespace TUtility.PooledAwait
{
    /// <summary>
    /// Like a ValueTaskCompletionSource, but the actual task will only become allocated
    /// if the .Task is consumed; this is useful for APIs where the consumer *may* consume a task
    /// </summary>
    public readonly struct LazyTaskCompletionSource : IDisposable, IEquatable<LazyTaskCompletionSource>
    {

        private static LazyTaskCompletionSource _completed, _canceled;

        /// <summary>
        /// A global LazyTaskCompletionSource that represents a completed operation
        /// </summary>
        public static LazyTaskCompletionSource CompletedTask
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _completed.IsValid ? _completed : _completed = new LazyTaskCompletionSource(LazyTaskState<Nothing>.CreateConstant(default));
        }

        /// <summary>
        /// A global LazyTaskCompletionSource that represents a cancelled operation
        /// </summary>
        public static LazyTaskCompletionSource CanceledTask
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _canceled.IsValid ? _canceled : _canceled = new LazyTaskCompletionSource(LazyTaskState<Nothing>.CreateCanceled());
        }

        /// <summary><see cref="Object.Equals(Object)"/></summary>
        public override bool Equals(object? obj) => obj is LazyTaskCompletionSource ltcs && _state == ltcs._state && _token == ltcs._token;
        /// <summary>
        /// 指示当前对象是否等于同一类型的另一个对象。
        /// </summary>
        /// <param name="ltcs">要比较的对象。</param>
        /// <returns>如果当前对象等于 other 参数，则为 true；否则为 false。</returns>
        public bool Equals(LazyTaskCompletionSource ltcs) => _state == ltcs._state && _token == ltcs._token;
        /// <summary><see cref="Object.GetHashCode"/></summary>
        public override int GetHashCode() => (_state == null ? 0 : _state.GetHashCode()) ^ _token;
        /// <summary><see cref="Object.ToString"/></summary>
        public override string ToString() => nameof(LazyTaskCompletionSource);

        private readonly LazyTaskState<Nothing> _state;
        private readonly short _token;

        /// <summary>
        /// Gets the task associated with this instance
        /// </summary>
        public Task Task => _state?.GetTask(_token) ?? PooledAwaitThrowHelper.ThrowInvalidOperationException<Task>();

        /// <summary>
        /// 初始化 LazyTaskCompletionSource 结构。
        /// </summary>
        /// <param name="state">延迟任务状态。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private LazyTaskCompletionSource(LazyTaskState<Nothing> state)
        {
            _state = state;
            _token = state.Version;
        }

        /// <summary>
        /// Create a new instance; this instance should be disposed when it is known to be unwanted
        /// </summary>
        /// <returns>LazyTaskCompletionSource 实例。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static LazyTaskCompletionSource Create()
            => new LazyTaskCompletionSource(LazyTaskState<Nothing>.Create());

        /// <summary>
        /// Set the result of the operation
        /// </summary>
        /// <returns>如果设置成功，则为 true；否则为 false。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySetResult() => _state?.TrySetResult(_token, default) == true;

        /// <summary>
        /// Set the result of the operation
        /// </summary>
        /// <param name="cancellationToken">取消令牌。</param>
        /// <returns>如果设置成功，则为 true；否则为 false。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySetCanceled(CancellationToken cancellationToken = default) => _state?.TrySetCanceled(_token, cancellationToken) == true;

        /// <summary>
        /// Set the result of the operation
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetResult()
        {
            if (!TrySetResult()) PooledAwaitThrowHelper.ThrowInvalidOperationException();
        }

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
        public static bool operator ==(LazyTaskCompletionSource left, LazyTaskCompletionSource right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// 比较两个 LazyTaskCompletionSource 是否不相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值不相等，则为 true；否则为 false。</returns>
        public static bool operator !=(LazyTaskCompletionSource left, LazyTaskCompletionSource right)
        {
            return !(left == right);
        }
    }
}
