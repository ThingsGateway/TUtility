using System.Text.Json;

using TUtility.Json.Extension;

using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>验证公共 JSON 服务、基础上下文与变量类型元数据统一使用数值数组传递字节值。</summary>
public sealed class SystemTextJsonByteArrayTests
{
    /// <summary>空数组、单字节和边界值必须保持数组形态，并能通过变量元数据还原为字节数组。</summary>
    [Theory]
    [InlineData("[]", new byte[] { })]
    [InlineData("[1]", new byte[] { 1 })]
    [InlineData("[0,1,127,128,255]", new byte[] { 0, 1, 127, 128, 255 })]
    public void ByteArray_ShouldRoundTripAsNumericArray(string json, byte[] expected)
    {
        var serialized = JsonSerializer.Serialize(expected, FoundationJsonSerializerContext.Default.ByteArray);
        using var document = JsonDocument.Parse(json);
        var restored = JsonSerializer.Deserialize(document.RootElement, DataTypeEnum.Byte.GetJsonTypeInfo(true));

        Assert.Equal(json, serialized);
        Assert.Equal(json, expected.ToSystemTextJsonString(indented: false));
        Assert.Equal(expected, Assert.IsType<byte[]>(restored));
    }

    /// <summary>拒绝越界、非整数和非数值元素，避免非法输入被截断或隐式转换后下发设备。</summary>
    [Theory]
    [InlineData("[-1,0]")]
    [InlineData("[256,0]")]
    [InlineData("[1.5,0]")]
    [InlineData("[null,0]")]
    [InlineData("[true,0]")]
    [InlineData("[\"1\",0]")]
    [InlineData("[[1],0]")]
    public void ByteArray_WithInvalidElement_ShouldThrowJsonException(string json)
    {
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize(json, DataTypeEnum.Byte.GetJsonTypeInfo(true)));
    }
}
