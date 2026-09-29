

using System.Text.Json.Serialization;

namespace TUtility;


/// <summary>
/// 应用于多字节数据的解析或是生成格式
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DataFormatEnum>))]
public enum DataFormatEnum
{
    /// <summary>Big-Endian</summary>
    ABCD,

    /// <summary>Big-Endian Byte Swap</summary>
    BADC,

    /// <summary>Little-Endian Byte Swap</summary>
    CDAB,

    /// <summary>Little-Endian</summary>
    DCBA,
}
