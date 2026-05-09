namespace TUtility;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Unix 时间戳与 DateTime 之间的 JSON 转换器
/// </summary>
public sealed class SystemTextJsonUnixTimestampConverter : JsonConverter<DateTime>
{
    /// <summary>
    /// 从 JSON 读取 Unix 时间戳并转换为 DateTime
    /// </summary>
    /// <param name="reader">JSON 读取器</param>
    /// <param name="typeToConvert">要转换的类型</param>
    /// <param name="options">JSON 序列化选项</param>
    /// <returns>转换后的本地时间</returns>
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var timestamp = reader.GetInt64();
        return DateTimeOffset.FromUnixTimeSeconds(timestamp).LocalDateTime;
    }

    /// <summary>
    /// 将 DateTime 转换为 Unix 时间戳并写入 JSON
    /// </summary>
    /// <param name="writer">JSON 写入器</param>
    /// <param name="value">要转换的 DateTime 值</param>
    /// <param name="options">JSON 序列化选项</param>
    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        writer.WriteNumberValue(value.DateTimeToUnixTimestamp());
    }
}
