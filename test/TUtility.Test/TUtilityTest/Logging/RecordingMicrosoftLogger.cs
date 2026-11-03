using Microsoft.Extensions.Logging;

using System.Collections.Concurrent;

namespace TUtility.Test.CommonTest;

/// <summary>记录宿主筛选后实际交付给提供器的业务消息。</summary>
/// <param name="category">业务日志来源。</param>
/// <param name="entries">当前测试拥有的分发记录队列。</param>
internal sealed class RecordingMicrosoftLogger(string category, ConcurrentQueue<MicrosoftLogEntry> entries) : ILogger
{
    /// <summary>测试仅观察分发结果，不持有调用方作用域。</summary>
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    /// <summary>输出等级由宿主筛选，关闭等级不作为有效记录。</summary>
    public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => logLevel != Microsoft.Extensions.Logging.LogLevel.None;

    /// <summary>保留格式化消息与原始异常，以便和文件记录核对。</summary>
    public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        entries.Enqueue(new(category, logLevel, formatter(state, exception), exception));
    }
}
