using Microsoft.Extensions.Logging;

using System.Text;
using System.Text.Json.Serialization;

using TouchSocket.Core;

namespace TUtility.Log;

/// <summary>控制台输出日志</summary>
public class ConsoleLog : Logger
{
    private readonly UltraMpscQueue<(LogLevel level, string msg)> _Logs = new();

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
    /// 非重入定时器是唯一消费者，按本轮队列长度输出，持续追加的日志留给下轮。
    /// </summary>
    /// <param name="state">状态对象。</param>
    protected virtual void DoWrite(object? state)
    {
        var remaining = _Logs.Count;
        while (remaining-- > 0 && _Logs.TryDequeue(out var e))
        {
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


    /// <summary>
    /// 将日志数据加入队列。
    /// </summary>
    /// <param name="level">level。</param>
    /// <param name="data">日志数据。</param>
    protected void Enqueue(LogLevel level, string data) => _Logs.Enqueue((level, data));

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
    /// 使用队列自身的计数判断是否接纳新日志。
    /// </summary>
    protected override bool Check() => !_Timer.Disposed && _Logs.Count <= 1024 * 16;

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
