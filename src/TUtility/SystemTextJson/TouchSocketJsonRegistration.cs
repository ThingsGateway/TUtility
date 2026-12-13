using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

using TouchSocket.Core;

using TUtility.Internal;
using TUtility.Json.Extension;
using TUtility.Log;

namespace TUtility;

/// <summary>在集成程序集初始化时接入日志输出与日志枚举的 JSON 表示。</summary>
internal static class TouchSocketJsonRegistration
{
    /// <summary>让字符串日志等级沿用基础服务的统一配置与解析器状态。</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Usage", "CA2255", Justification = "集成程序集加载时必须注册其日志转换器和诊断入口，保持 Core 独立。")]
    [ModuleInitializer]
    internal static void Initialize()
    {
        SystemTextJsonService.AddDefaultConverter(new JsonStringEnumConverter<LogLevel>());
        CoreTrace.Filter = static level => XTrace.Log.LogLevel <= GetLogLevel(level);
        CoreTrace.Writer = static (level, message, error) => XTrace.Log.Log(GetLogLevel(level), null, message ?? error?.Message, error);
    }

    /// <summary>将系统诊断等级映射到业务日志等级。</summary>
    private static LogLevel GetLogLevel(TraceEventType level) => level switch
    {
        TraceEventType.Critical => LogLevel.Critical,
        TraceEventType.Error => LogLevel.Error,
        TraceEventType.Warning => LogLevel.Warning,
        TraceEventType.Information => LogLevel.Info,
        _ => LogLevel.Debug
    };
}
