using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Linq;

namespace TUtility;

/// <summary>
/// <see cref="XElement"/> 的 System.Text.Json 转换器。
/// <para>
/// 序列化时将 XElement 转换为 XML 字符串；
/// 反序列化时从 XML 字符串恢复为 XElement。
/// </para>
/// </summary>
public sealed class SystemTextJsonXElementConverter : JsonConverter<XElement>
{
    /// <summary>
    /// 将 JSON 字符串反序列化为 <see cref="XElement"/>。
    /// </summary>
    /// <param name="reader">JSON 读取器。</param>
    /// <param name="typeToConvert">需要转换的目标类型。</param>
    /// <param name="options">JSON 序列化配置。</param>
    /// <returns>解析后的 XElement；JSON 为 null 或空字符串时返回 null。</returns>
    /// <exception cref="JsonException">
    /// JSON Token 不是字符串，或者字符串内容不是有效 XML 时抛出。
    /// </exception>
    public override XElement? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        // JSON 中的 null 对应 XElement null。
        if (reader.TokenType == JsonTokenType.Null)
            return null;

        // XElement 使用 XML 字符串进行 JSON 序列化，
        // 因此反序列化时要求 JSON Token 为 String。
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException(
                $"Expected JSON string for {nameof(XElement)}, " +
                $"but got {reader.TokenType}.");
        }

        var xml = reader.GetString();

        // 空字符串不是有效的 XElement。
        if (string.IsNullOrWhiteSpace(xml))
            return null;

        try
        {
            // 从 XML 字符串解析 XElement。
            return XElement.Parse(xml, LoadOptions.PreserveWhitespace);
        }
        catch (System.Xml.XmlException ex)
        {
            // 将 XML 解析异常转换成 System.Text.Json 的 JsonException。
            throw new JsonException(
                "The JSON string does not contain a valid XML element.",
                ex);
        }
    }

    /// <summary>
    /// 将 <see cref="XElement"/> 序列化为 JSON 字符串。
    /// </summary>
    /// <param name="writer">JSON 写入器。</param>
    /// <param name="value">需要序列化的 XElement。</param>
    /// <param name="options">JSON 序列化配置。</param>
    public override void Write(
        Utf8JsonWriter writer,
        XElement value,
        JsonSerializerOptions options)
    {
        // XElement 为 null 时写入 JSON null。
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        // 使用 SaveOptions.DisableFormatting 避免 XElement
        // 因格式化导致额外的换行和缩进。
        //
        // 例如：
        // <root><item>123</item></root>
        //
        // 会被序列化为：
        // "<root><item>123</item></root>"
        writer.WriteStringValue(
            value.ToString(SaveOptions.DisableFormatting));
    }
}