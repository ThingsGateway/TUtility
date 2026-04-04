namespace TUtility
{
    /// <summary>
    /// 调度任务接口。
    /// </summary>
    public interface IScheduledTask : IDisposable
    {
        /// <summary>
        /// 更改定时器参数。
        /// </summary>
        /// <param name="dueTime">到期时间。</param>
        /// <param name="period">周期。</param>
        /// <returns>如果更改成功，则为 true；否则为 false。</returns>
        bool Change(int dueTime, int period);

        /// <summary>
        /// 设置下一次触发时间。
        /// </summary>
        /// <param name="interval">间隔时间（毫秒）。</param>
        void SetNext(int interval);

        /// <summary>
        /// 启动任务。
        /// </summary>
        void Start();

        /// <summary>
        /// 停止任务。
        /// </summary>
        void Stop();

        /// <summary>执行周期</summary>
        public Int32 Period { get; }

        /// <summary>是否启用</summary>
        bool Enable { get; }
    }


}