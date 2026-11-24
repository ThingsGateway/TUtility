using System.Diagnostics;

namespace TUtility.Internal;

/// <summary>向系统诊断输出基础组件消息，由集成程序集按需接入业务日志。</summary>
internal static class CoreTrace
{
    /// <summary>集成程序集提供的输出入口，未接入时使用系统 Trace。</summary>
    internal static Action<TraceEventType, string?, Exception?>? Writer;

    /// <summary>集成程序集提供的等级过滤，避免未启用的诊断承担格式化成本。</summary>
    internal static Func<TraceEventType, bool>? Filter;

    /// <summary>检查当前日志输出是否接收指定等级。</summary>
    internal static bool IsEnabled(TraceEventType level) => Filter?.Invoke(level) ?? true;

    /// <summary>保留原始异常，并将组件诊断交给当前输出入口。</summary>
    internal static void Write(TraceEventType level, string? message = null, Exception? error = null)
    {
        if (!IsEnabled(level)) return;
        if (Writer is { } writer) writer(level, message, error);
        else Trace.WriteLine(error is null ? message : $"{message}{Environment.NewLine}{error}", level.ToString());
    }
}
