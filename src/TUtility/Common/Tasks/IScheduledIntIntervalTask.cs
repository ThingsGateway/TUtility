namespace TUtility
{
    /// <summary>
    /// 具有整数间隔的调度任务接口。
    /// </summary>
    public interface IScheduledIntIntervalTask
    {
        /// <summary>间隔时间（毫秒）</summary>
        int IntervalMS { get; }
    }
}