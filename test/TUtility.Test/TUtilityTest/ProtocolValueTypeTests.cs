using System.Text.Json;

using Xunit;

namespace TUtility.Test;

/// <summary>验证协议类型推断在 CLR 数组与 JSON 数组之间保留元素类型和数值精度边界。</summary>
public sealed class ProtocolValueTypeTests
{
    /// <summary>覆盖已知元素类型的空数组、协变数组及不能按首元素猜测的装箱数组。</summary>
    public static IEnumerable<object[]> ArrayCases()
    {
        yield return [Array.Empty<int>(), DataTypeEnum.Int32];
        yield return [new string?[] { null, "" }, DataTypeEnum.String];
        yield return [Array.Empty<object>(), DataTypeEnum.Object];
        yield return [new object[] { 1, 2 }, DataTypeEnum.Int32];
        yield return [new object[] { (sbyte)-1, (short)2 }, DataTypeEnum.Int16];
        yield return [new object[] { 1, 2L }, DataTypeEnum.Object];
        yield return [new object?[] { null, 1 }, DataTypeEnum.Object];
        yield return [new object[] { new[] { 1 }, new[] { 2 } }, DataTypeEnum.Object];
    }

    /// <summary>同类数组采用完整元素信息，混合、空或嵌套的装箱数组保留 Object。</summary>
    [Theory]
    [MemberData(nameof(ArrayCases))]
    public void ResolveValue_ArrayPreservesElementContract(object value, DataTypeEnum expected)
    {
        Assert.Equal(expected, ProtocolValueType.ResolveValue(value));
    }

    /// <summary>JSON 数组按全部元素的数值范围推断，不把 UInt64 或小数误窄化为首元素类型。</summary>
    [Theory]
    [InlineData("[1,2]", DataTypeEnum.Int64)]
    [InlineData("[18446744073709551615,18446744073709551614]", DataTypeEnum.UInt64)]
    [InlineData("[1.25,2.5]", DataTypeEnum.Decimal)]
    [InlineData("[1e100,2e100]", DataTypeEnum.Double)]
    [InlineData("[1,1.25]", DataTypeEnum.Object)]
    [InlineData("[1,18446744073709551615]", DataTypeEnum.Object)]
    [InlineData("[]", DataTypeEnum.Object)]
    [InlineData("[[1],[2]]", DataTypeEnum.Object)]
    [InlineData("[null,1]", DataTypeEnum.Object)]
    public void ResolveValue_JsonArrayPreservesNumericAndShapeBoundaries(string json, DataTypeEnum expected)
    {
        using var document = JsonDocument.Parse(json);
        Assert.Equal(expected, ProtocolValueType.ResolveValue(document.RootElement));
    }
}
