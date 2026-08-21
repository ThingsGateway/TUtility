using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml;

namespace TUtility;

/// <summary>
/// <see cref="XmlElement"/> 的 System.Text.Json 转换器。
/// <para>
/// 序列化时将 XmlElement 转换为 XML 字符串；
/// 反序列化时从 XML 字符串恢复为 XmlElement。
/// </para>
/// </summary>
public sealed class SystemTextJsonXmlElementConverter : JsonConverter<XmlElement>
{
    /// <summary>
    /// 将 JSON 字符串反序列化为 <see cref="XmlElement"/>。
    /// </summary>
    /// <param name="reader">JSON 读取器。</param>
    /// <param name="typeToConvert">需要转换的目标类型。</param>
    /// <param name="options">JSON 序列化配置。</param>
    /// <returns>解析后的 XmlElement；JSON 为 null 或空字符串时返回 null。</returns>
    /// <exception cref="JsonException">
    /// JSON Token 不是字符串，或者字符串内容不是有效 XML 时抛出。
    /// </exception>
    public override XmlElement? Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options)
    {
        // JSON 中的 null 对应 XmlElement null。
        if (reader.TokenType == JsonTokenType.Null)
            return null;

        // XmlElement 使用 XML 字符串进行序列化，
        // 因此反序列化时要求 JSON Token 为 String。
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException(
                $"Expected JSON string for {nameof(XmlElement)}, " +
                $"but got {reader.TokenType}.");
        }

        var xml = reader.GetString();

        // 空字符串没有有效的 XML Element。
        if (string.IsNullOrWhiteSpace(xml))
            return null;

        try
        {
            // 使用 XmlDocument 解析 XML 字符串。
            var document = new XmlDocument();

            document.LoadXml(xml);

            // XmlElement 对应 XML Document 的根元素。
            return document.DocumentElement;
        }
        catch (XmlException ex)
        {
            // 将 XML 解析异常转换成 System.Text.Json 使用的 JsonException，
            // 这样可以保持 JsonSerializer 的异常处理行为。
            throw new JsonException(
                "The JSON string does not contain a valid XML document.",
                ex);
        }
    }

    /// <summary>
    /// 将 <see cref="XmlElement"/> 序列化为 JSON 字符串。
    /// </summary>
    /// <param name="writer">JSON 写入器。</param>
    /// <param name="value">需要序列化的 XmlElement。</param>
    /// <param name="options">JSON 序列化配置。</param>
    public override void Write(
        Utf8JsonWriter writer,
        XmlElement value,
        JsonSerializerOptions options)
    {
        // XmlElement 为 null 时写入 JSON null。
        if (value is null)
        {
            writer.WriteNullValue();
            return;
        }

        // 使用 OuterXml 保留当前元素本身以及其所有子节点、属性。
        //
        // 例如：
        // <root id="1"><item>123</item></root>
        //
        // 会被序列化为 JSON 字符串：
        // "<root id=\"1\"><item>123</item></root>"
        writer.WriteStringValue(value.OuterXml);
    }
}