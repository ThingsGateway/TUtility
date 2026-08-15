using System.ComponentModel;
using System.Text.Json.Serialization;

using TouchSocket.Core;

namespace TUtility.Log;

/// <summary>日志基类。提供日志的基本实现</summary>
[EditorBrowsable(EditorBrowsableState.Advanced)]
public abstract class Logger : SafetyAsyncDisposableObject, ILog
{
    private LogLevel? _Level;
    /// <summary>日志等级，只输出大于等于该级别的日志，默认Info</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<LogLevel>))]
    public virtual LogLevel LogLevel
    {
        get
        {
            if (_Level != null) return _Level.Value;
            return LoggerOptions.Current.LogLevel;
        }
        set { _Level = value; }
    }

    /// <summary>日期时间格式</summary>
    public string? DateTimeFormat { get; set; } = "yyyy-MM-dd HH:mm:ss.ffff zz";

    /// <summary>
    /// 写入日志。
    /// </summary>
    /// <param name="logLevel">日志级别。</param>
    /// <param name="source">日志来源。</param>
    /// <param name="message">日志消息。</param>
    /// <param name="exception">异常信息。</param>
    public abstract void Log(LogLevel logLevel, object source, string message, Exception exception);

    /// <summary>
    /// 检查是否可以写日志。
    /// </summary>
    /// <returns>如果可以写日志，则为 true；否则为 false。</returns>
    protected virtual bool Check()
    {
        return true;
    }
    /// <summary>
    /// 安全异步释放资源。
    /// </summary>
    /// <param name="disposing">是否正在释放。</param>
    protected override Task SafetyDisposeAsync(bool disposing)
    {
        return Task.CompletedTask;
    }
    #region 静态空实现
    /// <summary>空日志实现</summary>
    public static Logger Null { get; } = new NullLogger();

    sealed class NullLogger : Logger
    {
        public override void Log(LogLevel logLevel, object source, string message, Exception exception)
        {
        }

    }
    #endregion


}
