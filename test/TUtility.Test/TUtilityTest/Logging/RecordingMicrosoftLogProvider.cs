using Microsoft.Extensions.Logging;

using System.Collections.Concurrent;

namespace TUtility.Test.CommonTest;

/// <summary>观察业务日志是否真实进入 Microsoft 日志管道，不依赖文件输出判断转发结果。</summary>
internal sealed class RecordingMicrosoftLogProvider : ILoggerProvider
{
    /// <summary>当前测试独占的日志分发记录。</summary>
    private readonly ConcurrentQueue<MicrosoftLogEntry> _entries = new();

    /// <summary>保留来源、等级、消息和异常的有序快照。</summary>
    public MicrosoftLogEntry[] Entries => _entries.ToArray();

    /// <summary>绑定实际业务来源和当前测试的记录队列。</summary>
    public ILogger CreateLogger(string categoryName) => new RecordingMicrosoftLogger(categoryName, _entries);

    /// <summary>记录队列由测试持有，不占用外部资源。</summary>
    public void Dispose()
    {
    }
}

/// <summary>Microsoft 提供器实际接收的一次业务日志记录。</summary>
internal sealed record MicrosoftLogEntry(string Category, Microsoft.Extensions.Logging.LogLevel Level, string Message, Exception? Exception);
