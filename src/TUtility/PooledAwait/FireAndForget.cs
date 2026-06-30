using System.Runtime.CompilerServices;

using TUtility.PooledAwait.Internal;

namespace TUtility.PooledAwait
{
    /// <summary>
    /// Represents an operation that completes at the first incomplete await,
    /// with the remainder continuing in the background
    /// </summary>
    [AsyncMethodBuilder(typeof(MethodBuilders.FireAndForgetMethodBuilder))]
    public readonly struct FireAndForget : IEquatable<FireAndForget>
    {
        /// <summary><see cref="Object.Equals(Object)"/></summary>
        public override bool Equals(object? obj) => true;
        /// <summary>
        /// 指示当前对象是否等于同一类型的另一个对象。
        /// </summary>
        /// <param name="other">要比较的对象。</param>
        /// <returns>如果当前对象等于 other 参数，则为 true；否则为 false。</returns>
        public bool Equals(FireAndForget other) => true;
        /// <summary><see cref="Object.GetHashCode"/></summary>
        public override int GetHashCode() => 0;
        /// <summary><see cref="Object.ToString"/></summary>
        public override string ToString() => nameof(FireAndForget);

        /// <summary>
        /// Raised when exceptions occur on fire-and-forget methods
        /// </summary>
        public static event Action<Exception>? Exception;

        /// <summary>
        /// 触发异常事件。
        /// </summary>
        /// <param name="exception">异常。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void OnException(Exception exception)
        {
            if (exception != null) Exception?.Invoke(exception);
        }

        /// <summary>
        /// Gets the instance as a value-task
        /// </summary>
        /// <returns>ValueTask 实例。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ValueTask AsValueTask() => default;

        /// <summary>
        /// Gets the instance as a task
        /// </summary>
        /// <returns>Task 实例。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static Task AsTask() => TaskUtils.CompletedTask;

        /// <summary>
        /// Gets the instance as a task
        /// </summary>
        /// <param name="_">FireAndForget 实例。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static implicit operator Task(FireAndForget _) => FireAndForget.AsTask();

        /// <summary>
        /// Gets the instance as a value-task
        /// </summary>
        /// <param name="_">FireAndForget 实例。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static implicit operator ValueTask(FireAndForget _) => FireAndForget.AsValueTask();

        /// <summary>
        /// Gets the awaiter for the instance
        /// </summary>
        /// <returns>等待器。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ValueTaskAwaiter GetAwaiter() => default(ValueTask).GetAwaiter();

        /// <summary>
        /// 比较两个 FireAndForget 是否相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值相等，则为 true；否则为 false。</returns>
        public static bool operator ==(FireAndForget left, FireAndForget right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// 比较两个 FireAndForget 是否不相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值不相等，则为 true；否则为 false。</returns>
        public static bool operator !=(FireAndForget left, FireAndForget right)
        {
            return !(left == right);
        }
    }
}
