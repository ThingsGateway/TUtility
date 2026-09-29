

using System.Text.Json.Serialization;

namespace TUtility.Extension;

/// <summary>
/// 连接类型枚举。
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<WhereType>))]
public enum WhereType
{
    /// <summary>与</summary>
    And = 0,
    /// <summary>或</summary>
    Or = 1,
    /// <summary>空</summary>
    Null = -1
}