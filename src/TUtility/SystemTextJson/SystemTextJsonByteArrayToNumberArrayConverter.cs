
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TUtility;

/// <summary>
/// 将 byte[] 序列化为数值数组，反序列化数值数组为 byte[]
/// </summary>
public class SystemTextJsonByteArrayToNumberArrayConverter : JsonConverter<byte[]>
{
    /// <summary>
    /// 读取 JSON 并转换为 byte[]。
    /// </summary>
    /// <param name="reader">JSON 读取器。</param>
    /// <param name="typeToConvert">要转换的类型。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>字节数组。</returns>
    public override byte[]? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray)
        {
            throw new JsonException("Expected StartArray token.");
        }

        var bytes = new List<byte>();
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray)
                break;

            if (reader.TokenType == JsonTokenType.Number)
            {
                if (reader.TryGetByte(out byte value))
                {
                    bytes.Add(value);
                }
                else
                {
                    throw new JsonException("Invalid number value for byte array.");
                }
            }
            else
            {
                throw new JsonException($"Unexpected token {reader.TokenType} in byte array.");
            }
        }

        return bytes.ToArray();
    }

    /// <summary>
    /// 将 byte[] 写入 JSON。
    /// </summary>
    /// <param name="writer">JSON 写入器。</param>
    /// <param name="value">要写入的字节数组。</param>
    /// <param name="options">序列化选项。</param>
    public override void Write(Utf8JsonWriter writer, byte[] value, JsonSerializerOptions options)
    {
        if (value == null)
        {
            writer.WriteNullValue();
            return;
        }

        writer.WriteStartArray();
        foreach (var b in value)
        {
            writer.WriteNumberValue(b);
        }
        writer.WriteEndArray();
    }
}
