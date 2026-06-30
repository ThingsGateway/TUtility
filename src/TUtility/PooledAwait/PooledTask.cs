using System.Runtime.CompilerServices;

using TUtility.PooledAwait.Internal;

namespace TUtility.PooledAwait
{
    /// <summary>
    /// A Task, but with a custom builder
    /// </summary>
    [AsyncMethodBuilder(typeof(MethodBuilders.PooledTaskMethodBuilder))]
    public readonly struct PooledTask : IEquatable<PooledTask>
    {
        /// <summary><see cref="Object.Equals(Object)"/></summary>
        public override bool Equals(object? obj) => obj is PooledTask pt && _task == pt._task;
        /// <summary>
        /// 指示当前对象是否等于同一类型的另一个对象。
        /// </summary>
        /// <param name="pt">要比较的对象。</param>
        /// <returns>如果当前对象等于 other 参数，则为 true；否则为 false。</returns>
        public bool Equals(PooledTask pt) => _task == pt._task;
        /// <summary><see cref="Object.GetHashCode"/></summary>
        public override int GetHashCode() => _task == null ? 0 : _task.GetHashCode();
        /// <summary><see cref="Object.ToString"/></summary>
        public override string ToString() => nameof(PooledTask);

        private readonly Task _task;

        /// <summary>
        /// 初始化 PooledTask 结构。
        /// </summary>
        /// <param name="task">任务。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal PooledTask(Task task) => _task = task;

        /// <summary>
        /// Gets the instance as a task
        /// </summary>
        /// <returns>Task 实例。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Task AsTask() => _task ?? TaskUtils.CompletedTask;

        /// <summary>
        /// Gets the instance as a task
        /// </summary>
        /// <param name="task">PooledTask 实例。</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]

        public static implicit operator Task(in PooledTask task) => task.AsTask();

        /// <summary>
        /// Gets the awaiter for the task
        /// </summary>
        /// <returns>等待器。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public TaskAwaiter GetAwaiter() => AsTask().GetAwaiter();

        /// <summary>
        /// Gets the configured awaiter for the task
        /// </summary>
        /// <param name="continueOnCapturedContext">是否在捕获的上下文中继续。</param>
        /// <returns>配置的等待器。</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ConfiguredTaskAwaitable ConfigureAwait(bool continueOnCapturedContext)
            => AsTask().ConfigureAwait(continueOnCapturedContext);

        /// <summary>
        /// Indicates whether this is an invalid default instance
        /// </summary>
        public bool IsNull
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _task == null;
        }

        /// <summary>
        /// 比较两个 PooledTask 是否相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值相等，则为 true；否则为 false。</returns>
        public static bool operator ==(PooledTask left, PooledTask right)
        {
            return left.Equals(right);
        }

        /// <summary>
        /// 比较两个 PooledTask 是否不相等。
        /// </summary>
        /// <param name="left">左操作数。</param>
        /// <param name="right">右操作数。</param>
        /// <returns>如果两个值不相等，则为 true；否则为 false。</returns>
        public static bool operator !=(PooledTask left, PooledTask right)
        {
            return !(left == right);
        }
    }
}
