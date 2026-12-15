using System.ComponentModel;

namespace TUtility;

/// <summary>核心设置</summary>
public class LoggerOptions
{
    /// <summary>
    /// 设置当前默认设置
    /// </summary>
    public static void SetCurrent(LoggerOptions loggerOptions)
    {
        Current = loggerOptions;
    }

    /// <summary>
    /// 默认设置
    /// </summary>
    public static LoggerOptions Current { get; private set; } = new LoggerOptions();

    #region 属性

    /// <summary>日志等级，只输出大于等于该级别的日志，默认 Information</summary>
    [Description("日志等级。只输出大于等于该级别的日志，默认 Information")]
    public Microsoft.Extensions.Logging.LogLevel LogLevel { get; set; } = Microsoft.Extensions.Logging.LogLevel.Information;

    /// <summary>控制台日志等级。为空时使用LogLevel，设置后控制台日志独立控制等级</summary>
    [Description("控制台日志等级。为空时使用LogLevel，设置后控制台日志独立控制等级")]
    public Microsoft.Extensions.Logging.LogLevel? ConsoleLogLevel { get; set; }

    /// <summary>文件日志目录。默认Log子目录</summary>
    [Description("文件日志目录。默认Log子目录")]
    public String LogPath { get; set; } = "Logs/XTrace";

    /// <summary>日志文件上限。超过上限后拆分新日志文件，默认5MB，0表示不限制大小</summary>
    [Description("日志文件上限。超过上限后拆分新日志文件，默认5MB，0表示不限制大小")]
    public Int32 LogFileMaxMegabytes { get; set; } = 5;

    /// <summary>日志文件备份。超过备份数后，最旧的文件将被删除，0表示不限制个数</summary>
    [Description("日志文件备份。超过备份数后，最旧的文件将被删除，网络安全法要求至少保存6个月日志，默认50，0表示不限制个数")]
    public Int32 LogFileBackups { get; set; } = 10;

    /// <summary>每个文本文件日志实例的待写条数上限，默认16384，必须为正数；满载拒绝新日志并累计丢弃数。</summary>
    [Description("每个文本文件日志实例的待写条数上限，默认16384，必须为正数；满载拒绝新日志并累计丢弃数")]
    public Int32 LogQueueCapacity { get; set; } = 16384;

    /// <summary>日志文件格式。默认{0:yyyy_MM_dd}.log，支持日志等级如 {1}_{0:yyyy_MM_dd}.log</summary>
#pragma warning disable CT0003 // String contains placeholders but is not interpolated
    [Description("日志文件格式。默认{0:yyyy_MM_dd}.log，支持日志等级如 {1}_{0:yyyy_MM_dd}.log")]
    public String LogFileFormat { get; set; } = "{0:yyyy_MM_dd}.log";
#pragma warning restore CT0003 // String contains placeholders but is not interpolated


    #endregion


}
