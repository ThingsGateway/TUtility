namespace TUtility;

/// <summary>
/// 调度任务帮助类。
/// </summary>
public static class ScheduledTaskHelper
{
    /// <summary>
    /// 根据间隔字符串获取调度任务。
    /// </summary>
    /// <param name="interval">间隔字符串，可以是整数毫秒或 Cron 表达式。</param>
    /// <param name="func">异步任务函数。</param>
    /// <param name="state">状态对象。</param>
    /// <param name="log">日志接口。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>调度任务。</returns>
    public static IScheduledTask GetTask(string interval, Func<object?, CancellationToken, Task> func, object? state, Microsoft.Extensions.Logging.ILogger log, CancellationToken cancellationToken)
    {
        if (int.TryParse(interval, out int intervalV))
        {
            var intervalMilliseconds = intervalV < 1 ? 1 : intervalV;
            return new ScheduledAsyncTask(intervalMilliseconds, func, state, log is null ? null : log.LogWarning, cancellationToken);
        }
        else
        {
            return new CronScheduledTask(interval, func, state, log is null ? null : log.LogWarning, cancellationToken);
        }
    }
    /// <summary>
    /// 根据间隔字符串获取调度任务。
    /// </summary>
    /// <param name="interval">间隔字符串，可以是整数毫秒或 Cron 表达式。</param>
    /// <param name="func">异步任务函数。</param>
    /// <param name="state">状态对象。</param>
    /// <param name="log">日志接口。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>调度任务。</returns>
    public static IScheduledTask GetTask(string interval, Func<object?, CancellationToken, ValueTask> func, object? state, Microsoft.Extensions.Logging.ILogger log, CancellationToken cancellationToken)
    {
        if (int.TryParse(interval, out int intervalV))
        {
            var intervalMilliseconds = intervalV < 1 ? 1 : intervalV;
            return new ScheduledAsyncTask(intervalMilliseconds, func, state, log is null ? null : log.LogWarning, cancellationToken);
        }
        else
        {
            return new CronScheduledTask(interval, func, state, log is null ? null : log.LogWarning, cancellationToken);
        }
    }
    /// <summary>
    /// 根据间隔字符串获取调度任务。
    /// </summary>
    /// <param name="interval">间隔字符串，可以是整数毫秒或 Cron 表达式。</param>
    /// <param name="action">同步任务操作。</param>
    /// <param name="state">状态对象。</param>
    /// <param name="log">日志接口。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>调度任务。</returns>
    public static IScheduledTask GetTask(string interval, Action<object?, CancellationToken> action, object? state, Microsoft.Extensions.Logging.ILogger log, CancellationToken cancellationToken)
    {
        if (int.TryParse(interval, out int intervalV))
        {
            var intervalMilliseconds = intervalV < 1 ? 1 : intervalV;
            return new ScheduledSyncTask(intervalMilliseconds, action, state, log is null ? null : log.LogWarning, cancellationToken);
        }
        else
        {
            return new CronScheduledTask(interval, action, state, log is null ? null : log.LogWarning, cancellationToken);
        }
    }
}
