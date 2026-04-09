using System.Collections.Concurrent;
using System.Text;
using TouchSocket.Core;

namespace TUtility.Log;

/// <summary>文本文件日志类。提供向文本文件写日志的能力</summary>
public class XTraceTextFileLog:  TextFileLog
{
    /// <inheritdoc/>
    protected internal XTraceTextFileLog(string path, bool isfile, string? fileFormat = null) : base(path, isfile, fileFormat)
    {
    }

    /// <summary>
    /// 写入日志。
    /// </summary>
    /// <param name="logLevel">日志级别。</param>
    /// <param name="source">日志来源。</param>
    /// <param name="message">日志消息。</param>
    /// <param name="exception">异常信息。</param>
    protected override void WriteLog(TouchSocket.Core.LogLevel logLevel, object? source, string message, Exception? exception)
    {
        if (!Check()) return;

        using var stringBuilder = new ValueStringBuilder();

        stringBuilder.Append(DateTime.UtcNow.ToString(DateTimeFormat));
        stringBuilder.Append(',');
        stringBuilder.Append(logLevel.ToString());
        stringBuilder.Append(',');
        stringBuilder.Append(source.ObjectToString());
        stringBuilder.Append(',');
        stringBuilder.Append(message);

        if (exception != null)
        {
            stringBuilder.Append(',');
            stringBuilder.Append(exception.ToString());
        }

        // 推入队列
        Enqueue(stringBuilder.ToString());

    }

}