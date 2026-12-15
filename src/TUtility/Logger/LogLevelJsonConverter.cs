using Microsoft.Extensions.Logging;

using System.Text.Json;
using System.Text.Json.Serialization;

namespace TUtility.Log;

/// <summary>保持日志接口和配置导出使用约定的等级名称。</summary>
public sealed class LogLevelJsonConverter() : JsonStringEnumConverter<LogLevel>(new LogLevelNamingPolicy())
{
    /// <summary>导出和筛选使用约定的 Info 名称，枚举值沿用 Microsoft 日志等级。</summary>
    private sealed class LogLevelNamingPolicy : JsonNamingPolicy
    {
        /// <summary>将信息级别写为 Info，其余等级使用枚举名称。</summary>
        public override string ConvertName(string name) => name == nameof(LogLevel.Information) ? "Info" : name;
    }
}
