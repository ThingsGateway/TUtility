using Microsoft.Extensions.Logging;

using System.Runtime.CompilerServices;

namespace TUtility.Log;

/// <summary>在业务来源和日志等级已知后按需构造原文，沿用 C# 默认插值的格式与区域设置。</summary>
[InterpolatedStringHandler]
public ref struct LogSourceInterpolatedStringHandler
{
    /// <summary>只有启用的消息才向默认处理器借用格式化缓冲。</summary>
    private DefaultInterpolatedStringHandler _text;

    /// <summary>与编译器是否执行插值表达式的判定一致。</summary>
    internal readonly bool Enabled;

    /// <summary>分类名称只解析一次，其他日志器仍接收原始来源对象。</summary>
    internal readonly object? Source;

    /// <summary>分类日志器联合判断文件和宿主，设备日志器保留原始来源对象。</summary>
    public LogSourceInterpolatedStringHandler(int literalLength, int formattedCount, ILogger logger, LogLevel level,
        object? source, out bool shouldAppend)
    {
        if (logger is ICategoryLogger categorized)
        {
            var category = source?.ToString();
            Source = category;
            shouldAppend = categorized.IsEnabled(level, category);
        }
        else
        {
            Source = source;
            shouldAppend = logger.IsEnabled(level);
        }
        Enabled = shouldAppend;
        _text = Enabled ? new DefaultInterpolatedStringHandler(literalLength, formattedCount) : default;
    }

    /// <summary>原样保留正文中的字面量与转义大括号。</summary>
    public void AppendLiteral(string value) => _text.AppendLiteral(value);

    /// <summary>按调用方给定的对齐和格式处理类型化参数。</summary>
    public void AppendFormatted<T>(T value, int alignment = 0, string? format = null) =>
        _text.AppendFormatted(value, alignment, format);

    /// <summary>没有可推断类型的空值沿用默认插值行为。</summary>
    public void AppendFormatted(object? value, int alignment = 0, string? format = null) =>
        _text.AppendFormatted(value, alignment, format);

    /// <summary>字符切片只在构造当前消息时使用。</summary>
    public void AppendFormatted(ReadOnlySpan<char> value, int alignment = 0, string? format = null) =>
        _text.AppendFormatted(value, alignment, format);

    /// <summary>将已启用消息交给日志器并归还格式化缓冲。</summary>
    internal string GetFormattedText() => _text.ToStringAndClear();
}
