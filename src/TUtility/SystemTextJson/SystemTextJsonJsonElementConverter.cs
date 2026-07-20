//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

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

    private static void WriteNumber(Utf8JsonWriter writer, JsonElement value)
    {
        // ⚡ 优先整数（最快 + 精度安全）
        if (value.TryGetInt32(out var i))
        {
            writer.WriteNumberValue(i);
            return;
        }

        if (value.TryGetInt64(out var l))
        {
            writer.WriteNumberValue(l);
            return;
        }

        // ⚠️ 注意：double 有精度问题，只用于普通浮点
        if (value.TryGetDouble(out var d))
        {
            writer.WriteNumberValue(d);
            return;
        }

        // 🚀 最终兜底：原始文本（保证绝对精度）
        writer.WriteRawValue(value.GetRawText());
    }
}