using Microsoft.Extensions.Logging;

namespace TUtility.Log;

/// <summary>向共享文件和宿主日志分发同一条业务记录，两路各自过滤，资源由容器管理。</summary>
public sealed class MicrosoftLog : ICategoryLogger
{
    /// <summary>所有分类共用文件队列及其当前等级配置。</summary>
    private readonly TextFileLog _file;

    /// <summary>动态来源直接复用宿主工厂的分类缓存。</summary>
    private readonly ILoggerFactory _factory;

    /// <summary>空引用表示来源由每条业务记录决定。</summary>
    private readonly string? _category;

    /// <summary>固定分类或默认分类的宿主日志器，保留宿主动态调整过滤规则的能力。</summary>
    private readonly ILogger _host;

    /// <summary>创建支持逐条指定来源的业务日志器。</summary>
    public MicrosoftLog(TextFileLog file, ILoggerFactory loggerFactory) : this(file, loggerFactory, null) { }

    /// <summary>只绑定分类实例，文件与宿主的启用状态在每次记录时判断。</summary>
    private MicrosoftLog(TextFileLog file, ILoggerFactory factory, string? category)
    {
        _file = file;
        _factory = factory;
        _category = category;
        _host = factory.CreateLogger(category ?? string.Empty);
    }

    /// <inheritdoc/>
    public ILogger ForCategory(string category) =>
        _category == category ? this : new MicrosoftLog(_file, _factory, category);

    /// <summary>未绑定时按默认宿主分类判断，显式来源由带来源的重载判断。</summary>
    public bool IsEnabled(LogLevel logLevel) => IsEnabled(logLevel, null);

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel level, string? source) =>
        level != LogLevel.None && (_file.IsEnabled(level) || GetHost(source).IsEnabled(level));

    /// <summary>同一来源复用已绑定实例，转发子进程输出时按子进程自己的分类过滤。</summary>
    private ILogger GetHost(string? source) =>
        string.IsNullOrEmpty(source) || source == _category ? _host : _factory.CreateLogger(source);

    /// <summary>使用宿主维护的作用域，将异步上下文传递给已注册提供器。</summary>
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull =>
        _host.BeginScope(state);

    /// <inheritdoc/>
    void ICategoryLogger.WriteSource(LogLevel level, string? source, string message, Exception? exception) =>
        Write(level, source, new EventId(0, source), message, exception, static (text, _) => text);

    /// <summary>原生结构化事件仍归属绑定分类，事件名不改变该分类的过滤规则。</summary>
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => Write(logLevel, _category ?? eventId.Name, eventId, state, exception, formatter);

    /// <summary>向宿主保留结构化参数和异常，文件只在等级允许时格式化。</summary>
    private void Write<TState>(LogLevel logLevel, string? category, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (logLevel == LogLevel.None) return;
        if (_file.IsEnabled(logLevel))
            _file.Log(logLevel, eventId.Name ?? _category!, formatter(state, exception), exception!);
        var host = GetHost(category);
        if (host.IsEnabled(logLevel))
            host.Log(logLevel, eventId, state, exception, formatter);
    }
}
