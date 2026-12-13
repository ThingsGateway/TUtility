using System.Text.Json;

namespace TUtility;

/// <summary>从 CLR 值或 JSON 值推断通用数据类型，供协议发布等场景使用。</summary>
public static class ProtocolValueType
{
    /// <summary>同类标量或一维数组保留元素类型，混合、空和嵌套数组保留 Object 供协议决定表达。</summary>
    public static DataTypeEnum ResolveValue(object value)
    {
        if (value is JsonElement json)
        {
            if (json.ValueKind == JsonValueKind.Array) return ResolveElements(json.EnumerateArray().Select(static element => (object?)element));
            return json.ValueKind switch
            {
                JsonValueKind.True or JsonValueKind.False => DataTypeEnum.Boolean,
                JsonValueKind.String => DataTypeEnum.String,
                JsonValueKind.Number when json.TryGetInt64(out _) => DataTypeEnum.Int64,
                JsonValueKind.Number when json.TryGetUInt64(out _) => DataTypeEnum.UInt64,
                JsonValueKind.Number when json.TryGetDecimal(out _) => DataTypeEnum.Decimal,
                JsonValueKind.Number => DataTypeEnum.Double,
                _ => DataTypeEnum.Object
            };
        }
        var type = value.GetType();
        if (type == typeof(object[])) return ResolveElements((object[])value);
        if (value is Array) type = type.GetElementType()!;
        return type == typeof(sbyte) ? DataTypeEnum.Int16 : Type.GetTypeCode(type).GetDataType();
    }

    /// <summary>一次枚举核对元素一致性，不分配第二份数据或按首元素猜测整个数组。</summary>
    private static DataTypeEnum ResolveElements(IEnumerable<object?> values)
    {
        var elementType = DataTypeEnum.Object;
        foreach (var value in values)
        {
            if (value is null or Array || value is JsonElement { ValueKind: JsonValueKind.Array }) return DataTypeEnum.Object;
            var current = ResolveValue(value);
            if (current == DataTypeEnum.Object || elementType != DataTypeEnum.Object && elementType != current) return DataTypeEnum.Object;
            elementType = current;
        }
        return elementType;
    }
}
