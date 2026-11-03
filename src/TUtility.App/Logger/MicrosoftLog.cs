using Microsoft.Extensions.Logging;

using MicrosoftLogLevel = Microsoft.Extensions.Logging.LogLevel;
using TouchLogLevel = TouchSocket.Core.LogLevel;

namespace TUtility.Log;

/// <summary>将业务日志转交 Microsoft 日志管道，使宿主的控制台和系统日志提供器收到同一条记录。</summary>
public sealed class MicrosoftLog : Logger
{
    /// <summary>由宿主容器拥有的日志工厂，本输出器不负责释放。</summary>
    private readonly ILoggerFactory _loggerFactory;

    /// <summary>接入宿主已有的日志工厂，允许各系统提供器独立控制输出等级。</summary>
    public MicrosoftLog(ILoggerFactory loggerFactory)
    {
        ArgumentNullException.ThrowIfNull(loggerFactory);
        _loggerFactory = loggerFactory;
        LogLevel = TouchLogLevel.Trace;
    }

    /// <summary>保留业务来源、消息和原始异常，并按宿主提供器的规则分发。</summary>
    /// <remarks>来源应使用稳定的分类名称；默认的 Microsoft 日志工厂按名称缓存日志器，动态标识应放在消息中。</remarks>
    public override void Log(TouchLogLevel logLevel, object source, string message, Exception exception)
    {
        if (logLevel < LogLevel) return;
        var level = logLevel switch
        {
            TouchLogLevel.Trace => MicrosoftLogLevel.Trace,
            TouchLogLevel.Debug => MicrosoftLogLevel.Debug,
            TouchLogLevel.Info => MicrosoftLogLevel.Information,
            TouchLogLevel.Warning => MicrosoftLogLevel.Warning,
            TouchLogLevel.Error => MicrosoftLogLevel.Error,
            TouchLogLevel.Critical => MicrosoftLogLevel.Critical,
            _ => MicrosoftLogLevel.None
        };
        if (level == MicrosoftLogLevel.None) return;
        _loggerFactory.CreateLogger(source?.ToString() ?? string.Empty)
            .Log(level, default, message, exception, static (state, _) => state);
    }
}
