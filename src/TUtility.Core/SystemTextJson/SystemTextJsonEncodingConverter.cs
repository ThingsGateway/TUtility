

using System.Text;
using System.Text.Json;

namespace TUtility;


/// <inheritdoc/>
public class SystemTextJsonEncodingConverter : System.Text.Json.Serialization.JsonConverter<Encoding>
{
    /// <inheritdoc/>
    public override Encoding? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        // 从 JSON 中读取编码名称，并创建对应的 Encoding 对象
        string? encodingName = reader.GetString();
        return Encoding.GetEncoding(encodingName ?? Encoding.UTF8.WebName);
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, Encoding value, JsonSerializerOptions options)
    {
        // 将 Encoding 对象的编码名称作为字符串写入 JSON
        writer.WriteStringValue(value?.WebName);
    }
}
