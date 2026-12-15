

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

using TouchSocket.Core;

using TUtility.Log;

namespace TUtility;

/// <summary>
/// 日志帮助类。
/// </summary>
public static partial class LoggerHelper
{
    [GeneratedRegex(@"[\\/:*?""<>|\x00-\x1F]", RegexOptions.Compiled)]
    private static partial Regex SanitizeFileNameRegex();

    /// <summary>
    /// 将文件名或文件夹名中非法字符替换为下划线，保留中文字符。
    /// 支持 Windows、Linux 和 macOS 合法文件名。
    /// </summary>
    public static string SanitizeFileName(this string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "_";

        name = SanitizeFileNameRegex().Replace(name, "_");

        name = name.TrimEnd('.', ' ');

        return string.IsNullOrWhiteSpace(name) ? "_" : name;
    }

    /// <summary>
    /// GetDebugLogBasePath
    /// </summary>
    public static string GetDebugLogBasePath()
    {
        return PathHelper.CombinePathReplace("Logs", "DebugLog");
    }

    /// <summary>
    /// 获取DEBUG日志路径
    /// </summary>
    /// <param name="channelId"></param>
    /// <returns></returns>
    public static string GetDebugLogPath(this string channelId)
    {
        return PathHelper.CombinePathReplace(GetDebugLogBasePath(), $"{channelId.SanitizeFileName()}.db");
    }

    /// <summary>
    /// GetLogBasePath
    /// </summary>
    public static string GetChannelLogBasePath()
    {
        return PathHelper.CombinePathReplace("Logs", "ChannelLog");
    }

    /// <summary>
    /// 获取日志路径
    /// </summary>
    /// <param name="channelId"></param>
    /// <returns></returns>
    public static string GetChannelLogPath(this string channelId)
    {
        var name = channelId.SanitizeFileName();
        return PathHelper.CombinePathReplace(GetChannelLogBasePath(), $"{name}.db");
    }

    /// <summary>
    /// GetLogBasePath
    /// </summary>
    public static string GetDeviceLogBasePath()
    {
        return PathHelper.CombinePathReplace("Logs", "DeviceLog");
    }

    /// <summary>
    /// 获取日志路径
    /// </summary>
    /// <param name="DeviceId"></param>
    /// <returns></returns>
    public static string GetDeviceLogPath(this string DeviceId)
    {
        return PathHelper.CombinePathReplace(GetDeviceLogBasePath(), $"{DeviceId.SanitizeFileName()}.db");
    }

    #region 日志

    /// <summary>为独立通信组件配置既有日志，使传输和插件共用调用方维护的记录器。</summary>
    public static IServiceCollection AddTouchSocketLogger(this IServiceCollection services, ILogger logger)
    {
        services.AddLoggerInfrastructure();
        return services.AddSingleton<ILoggerFactory>(_ => new ConfiguredLoggerFactory(logger));
    }

    /// <summary>独立通信组件的所有分类使用同一记录器，其释放由调用方管理。</summary>
    private sealed class ConfiguredLoggerFactory(ILogger logger) : ILoggerFactory
    {
        /// <inheritdoc/>
        public ILogger CreateLogger(string categoryName) => logger;

        /// <summary>此工厂固定使用配置的日志输出。</summary>
        public void AddProvider(ILoggerProvider provider) =>
            throw new NotSupportedException("The configured transport logger does not accept additional providers.");

        /// <summary>记录器的生命周期由配置调用方管理。</summary>
        public void Dispose() { }
    }


    /// <summary>为固定来源预先绑定宿主分类，普通日志器和设备日志器沿用原实例。</summary>
    public static ILogger ForCategory(this ILogger logger, string category) =>
        logger is ICategoryLogger categorized ? categorized.ForCategory(category) : logger;

    /// <summary>只有当前来源有可用输出时才计算插值表达式，异常独立传递。</summary>
    public static void LogSource(this ILogger logger, LogLevel level, object? source,
        [InterpolatedStringHandlerArgument(nameof(logger), nameof(level), nameof(source))] ref LogSourceInterpolatedStringHandler message,
        Exception? exception = null)
    {
        if (message.Enabled)
            logger.LogSource(level, message.Source, message.GetFormattedText(), exception);
    }

    /// <summary>向本地输出传递原始来源对象，向宿主日志传递来源名称和已格式化的消息。</summary>
    public static void LogSource(this ILogger logger, LogLevel level, object? source, string message, Exception? exception = null)
    {
        if (logger is Logger output)
        {
            output.Log(level, source!, message, exception!);
            return;
        }
        if (logger is ICategoryLogger categorized)
            categorized.WriteSource(level, source?.ToString(), message, exception);
        else if (logger.IsEnabled(level))
            logger.Log(level, new EventId(0, source?.ToString()), message, exception, static (text, _) => text);
    }

    /// <summary>将已格式化的错误正文按原文写入，保留其中的大括号。</summary>
    public static void LogError(this ILogger logger, string msg) => logger.LogSource(LogLevel.Error, null, msg);

    /// <summary>写入错误正文并保留独立的异常对象。</summary>
    public static void LogError(this ILogger logger, Exception ex, string msg) => logger.LogSource(LogLevel.Error, null, msg, ex);

    /// <summary>以异常消息为错误正文，保留堆栈。</summary>
    public static void LogError(this ILogger logger, Exception ex) => logger.LogError(ex, ex.Message);

    /// <summary>按原文写入已格式化的提示信息。</summary>
    public static void LogInformation(this ILogger logger, string msg) => logger.LogSource(LogLevel.Information, null, msg);

    /// <summary>按原文写入已格式化的调试信息。</summary>
    public static void LogDebug(this ILogger logger, string msg) => logger.LogSource(LogLevel.Debug, null, msg);

    /// <summary>按原文写入已格式化的跟踪信息。</summary>
    public static void LogTrace(this ILogger logger, string msg) => logger.LogSource(LogLevel.Trace, null, msg);

    /// <summary>写入警告正文并保留独立的异常对象。</summary>
    public static void LogWarning(this ILogger logger, Exception? ex, string msg) => logger.LogSource(LogLevel.Warning, null, msg, ex);

    /// <summary>以异常消息为警告正文，保留堆栈。</summary>
    public static void LogWarning(this ILogger logger, Exception ex) => logger.LogWarning(ex, ex.Message);

    /// <summary>按原文写入已格式化的警告信息。</summary>
    public static void LogWarning(this ILogger logger, string msg) => logger.LogSource(LogLevel.Warning, null, msg);

    #endregion 日志
}
