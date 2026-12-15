using Microsoft.Extensions.Logging;

using System.Text;
using System.Text.Json.Serialization;

using TouchSocket.Core;

namespace TUtility.Log;

/// <summary>控制台输出日志</summary>
public class ConsoleLog : Logger
{
    private readonly UltraMpscQueue<(LogLevel level, string msg)> _Logs = new();
    private volatile Int32 _logCount;
    private Int32 _writing;
    /// <summary>默认实例</summary>
    public static readonly ConsoleLog Default = new();

    private readonly TimerX _Timer;

    private ConsoleLog()
    {
        _Timer = new TimerX(DoWrite, null, 0_000, 500) { Async = true };
    }

    /// <summary>控制台日志等级。优先使用ConsoleLogLevel，为空时回退到全局LogLevel</summary>
    [JsonConverter(typeof(LogLevelJsonConverter))]
    public override LogLevel LogLevel
    {
        get
        {
            var consoleLevel = LoggerOptions.Current.ConsoleLogLevel;
            if (consoleLevel != null) return consoleLevel.Value;
            return base.LogLevel;
        }
        set { base.LogLevel = value; }
    }

    /// <summary>
    /// 安全异步释放资源。
    /// </summary>
    /// <param name="disposing">是否正在释放。</param>
    protected override async Task SafetyDisposeAsync(bool disposing)
    {
        if (this == Default) return;
        _Timer.SafeDispose();
        await base.SafetyDisposeAsync(disposing).ConfigureAwait(false);
    }
    /// <summary>
    /// 执行写入操作。
    /// </summary>
    /// <param name="state">状态对象。</param>
    protected virtual void DoWrite(object? state)
    {
        try
        {
            if (_Logs.IsEmpty) return;

            if (Interlocked.CompareExchange(ref _writing, 1, 0) != 0) return;

            // 依次把队列日志写入文件
            while (_Logs.TryDequeue(out var e))
            {
                Interlocked.Decrement(ref _logCount);

                var oldColor = Console.ForegroundColor;

                Console.ForegroundColor = e.level switch
                {
                    LogLevel.Information => ConsoleColor.Green,
                    LogLevel.Warning => ConsoleColor.Yellow,
                    LogLevel.Error => ConsoleColor.Red,
                    _ => oldColor
                };

                Console.WriteLine();
                Console.WriteLine(e.msg);
                Console.WriteLine();

                Console.ForegroundColor = oldColor;
            }
        }
        finally
        {
            _writing = 0;
        }
    }


    /// <summary>
    /// 将日志数据加入队列。
    /// </summary>
    /// <param name="level">level。</param>
    /// <param name="data">日志数据。</param>
    protected void Enqueue(LogLevel level, string data)
    {
        _Logs.Enqueue((level, data));
        Interlocked.Increment(ref _logCount);
    }

    /// <inheritdoc/>
    public override void Log(LogLevel logLevel, object source, string message, Exception exception)
    {
        if (logLevel < LogLevel)
        {
            return;
        }
        WriteLog(logLevel, source, message, exception);
    }

    /// <summary>
    /// 检查是否可以写日志。
    /// </summary>
    /// <returns>如果可以写日志，则为 true；否则为 false。</returns>
    protected override bool Check()
    {
        if (_Timer.Disposed) return false;

        if (_logCount > 1024 * 16) return false;
        return true;
    }

    /// <summary>
    /// 写入日志。
    /// </summary>
    /// <param name="logLevel">日志级别。</param>
    /// <param name="source">日志来源。</param>
    /// <param name="message">日志消息。</param>
    /// <param name="exception">异常信息。</param>
    protected void WriteLog(LogLevel logLevel, object source, string message, Exception exception)
    {
        if (!Check()) return;

        using var stringBuilder = new ValueStringBuilder();

        stringBuilder.Append(DateTime.UtcNow.ToString(DateTimeFormat));
        stringBuilder.Append('\t');
        stringBuilder.Append(logLevel.ToString());
        stringBuilder.Append('\t');
        stringBuilder.Append(source.ObjectToString());
        stringBuilder.Append('\t');
        stringBuilder.Append(message);

        if (exception != null)
        {
            stringBuilder.Append('\t');
            stringBuilder.Append(exception.ToString());
        }

        // 推入队列
        Enqueue(logLevel, stringBuilder.ToString());

    }

}
