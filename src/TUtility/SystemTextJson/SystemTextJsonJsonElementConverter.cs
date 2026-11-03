

using System.Text.Json;
using System.Text.Json.Serialization;

namespace TUtility;

/// <inheritdoc/>
public class SystemTextJsonJsonElementConverter : JsonConverter<JsonElement>
{
    /// <inheritdoc/>
    public override JsonElement Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var doc = JsonDocument.ParseValue(ref reader);
        return doc.RootElement.Clone();
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, JsonElement value, JsonSerializerOptions options)
    {
        WriteElement(writer, value);
    }

    private static void WriteElement(Utf8JsonWriter writer, JsonElement value)
    {
        switch (value.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();

                foreach (var prop in value.EnumerateObject())
                {
                    // 这里用 string 没问题（JsonElement 内部已缓存）
                    writer.WritePropertyName(prop.Name);
                    WriteElement(writer, prop.Value);
                }

                writer.WriteEndObject();
                break;

            case JsonValueKind.Array:
                writer.WriteStartArray();

                foreach (var item in value.EnumerateArray())
                {
                    WriteElement(writer, item);
                }

                writer.WriteEndArray();
                break;

            case JsonValueKind.String:
                var str = value.GetString();
                if (str is null)
                    writer.WriteNullValue();
                else
                    writer.WriteStringValue(str);
                break;

            case JsonValueKind.Number:
                WriteNumber(writer, value);
                break;

            case JsonValueKind.True:
                writer.WriteBooleanValue(true);
                break;

            case JsonValueKind.False:
                writer.WriteBooleanValue(false);
                break;

            case JsonValueKind.Null:
            case JsonValueKind.Undefined:
                writer.WriteNullValue();
                break;

            default:
                // 理论兜底（不会进）
                writer.WriteRawValue(value.GetRawText());
                break;
        }
    }

    /// <summary>直接写入已经验证的 JSON 数字，保留 UInt64、高精度小数及大指数，避免经 Double 舍入或溢出。</summary>
    private static void WriteNumber(Utf8JsonWriter writer, JsonElement value)
    {
        value.WriteTo(writer);
    }
}
