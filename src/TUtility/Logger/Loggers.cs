using Microsoft.Extensions.Logging;

using System.ComponentModel;

namespace TUtility.Log;

/// <summary>
/// 日志记录器组。管理多个日志记录器。
/// </summary>
[EditorBrowsable(EditorBrowsableState.Advanced)]
public class Loggers : Logger
{
    private readonly List<Logger> m_logs = new List<Logger>();

    /// <summary>源名称</summary>
    public string SourceName { get; set; } = string.Empty;
    /// <summary>
    /// 一组日志记录器
    /// </summary>
    public Loggers(string sourceName)
    {
        this.LogLevel = LogLevel.Trace;
        SourceName = sourceName;
    }

    /// <summary>
    /// 组内的日志记录器
    /// </summary>
    public IEnumerable<Logger> Logs => this.m_logs.ToArray();

    /// <summary>
    /// 添加日志组件
    /// </summary>
    public void AddLogger(Logger logger)
    {
        this.m_logs.Add(logger);
    }


    /// <summary>
    /// 移除指定日志日志
    /// </summary>
    public bool RemoveLogger(Logger logger)
    {
        return this.m_logs.Remove(logger);
    }

    /// <summary>
    /// 移除指定类型的所有日志。
    /// </summary>
    public int RemoveLogger(Type loggerType)
    {
        return this.m_logs.RemoveAll(a => a.GetType() == loggerType);
    }

    /// <inheritdoc/>
    public override void Log(LogLevel logLevel, object source, string message, Exception? exception)
    {
        try
        {
            if (LogLevel > logLevel) return;
            if (!string.IsNullOrEmpty(SourceName)) source = SourceName;
            foreach (var log in this.m_logs)
            {
                log.Log(logLevel, source, message, exception!);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Loggers.Log error: {ex}");
        }
    }

    /// <summary>
    /// 安全异步释放资源。
    /// </summary>
    /// <param name="disposing">是否正在释放。</param>
    protected override async Task SafetyDisposeAsync(bool disposing)
    {
        foreach (var log in this.m_logs)
        {
            await log.SafeDisposeAsync().ConfigureAwait(false);
        }
        await base.SafetyDisposeAsync(disposing).ConfigureAwait(false);
    }

}