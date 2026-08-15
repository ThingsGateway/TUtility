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
using System.Text.Json.Nodes;

using TouchSocket.Core;

namespace TUtility.Json.Extension;

/// <summary>
/// System.Text.Json 扩展
/// </summary>
public static class SystemTextJsonExtension
{
    /// <summary>
    /// 默认Json规则
    /// </summary>
    public static SystemTextJsonService SystemTextJsonService => SystemTextJsonService.Default;

    /// <summary>
    /// 反序列化
    /// </summary>
    /// <param name="json">JSON 字符串。</param>
    /// <param name="type">目标类型。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    public static object FromSystemTextJsonString(this string json, Type type, JsonSerializerOptions? options = null)
    {
        return SystemTextJsonService.FromSystemTextJsonString(json, type, options);
    }
    /// <summary>
    /// 反序列化
    /// </summary>
    /// <param name="node">JSON 节点。</param>
    /// <param name="type">目标类型。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    public static object FromSystemTextJsonString(this JsonNode? node, Type type, JsonSerializerOptions? options = null)
    {
        return SystemTextJsonService.FromSystemTextJsonString(node, type, options);
    }
    /// <summary>
    /// 反序列化 JSON 元素。
    /// </summary>
    /// <param name="node">JSON 元素。</param>
    /// <param name="type">目标类型。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    public static object FromSystemTextJsonString(this JsonElement node, Type type, JsonSerializerOptions? options = null)
    {
        return SystemTextJsonService.FromSystemTextJsonString(node, type, options);
    }
    /// <summary>
    /// 反序列化
    /// </summary>
    /// <typeparam name="T">目标类型。</typeparam>
    /// <param name="json">JSON 字符串。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    public static T? FromSystemTextJsonString<T>(this string? json, JsonSerializerOptions? options = null)
    {
        return SystemTextJsonService.FromSystemTextJsonString<T>(json, options);
    }
    /// <summary>
    /// 反序列化
    /// </summary>
    /// <typeparam name="T">目标类型。</typeparam>
    /// <param name="json">JSON 字符串。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    public static T? FromSystemTextJsonString<T>(this Utf8JsonReader json, JsonSerializerOptions? options = null)
    {
        return SystemTextJsonService.FromSystemTextJsonString<T>(json, options);
    }
    /// <summary>
    /// 反序列化
    /// </summary>
    /// <typeparam name="T">目标类型。</typeparam>
    /// <param name="json">JSON 字符串。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    public static T? FromSystemTextJsonString<T>(this ReadOnlySequence<byte> json, JsonSerializerOptions? options = null)
    {
        return SystemTextJsonService.FromSystemTextJsonString<T>(json, options);
    }
    /// <summary>
    /// 反序列化
    /// </summary>
    /// <typeparam name="T">目标类型。</typeparam>
    /// <param name="json">JSON 字符串。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    public static T? FromSystemTextJsonString<T>(this ReadOnlySpan<byte> json, JsonSerializerOptions? options = null)
    {
        return (T?)SystemTextJsonService.FromSystemTextJsonString(json, typeof(T), options);
    }
    /// <summary>
    /// 反序列化
    /// </summary>
    /// <param name="type">目标类型。</param>
    /// <param name="json">JSON 字符串。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    public static object FromSystemTextJsonString(this Utf8JsonReader json, Type type, JsonSerializerOptions? options = null)
    {
        return SystemTextJsonService.FromSystemTextJsonString(json, type, options);
    }
    /// <summary>
    /// 反序列化
    /// </summary>
    /// <param name="type">目标类型。</param>
    /// <param name="json">JSON 字符串。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    public static object FromSystemTextJsonString(this ReadOnlySequence<byte> json, Type type, JsonSerializerOptions? options = null)
    {
        return SystemTextJsonService.FromSystemTextJsonString(json, type, options);
    }
    /// <summary>
    /// 反序列化
    /// </summary>
    /// <param name="type">目标类型。</param>
    /// <param name="json">JSON 字符串。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>反序列化后的对象。</returns>
    public static object FromSystemTextJsonString(this ReadOnlySpan<byte> json, Type type, JsonSerializerOptions? options = null)
    {
        return SystemTextJsonService.FromSystemTextJsonString(json, type, options);
    }
    /// <summary>
    /// 序列化
    /// </summary>
    /// <param name="item">要序列化的对象。</param>
    /// <param name="indented">是否缩进。</param>
    /// <param name="ignoreNull">是否忽略空值。</param>
    /// <returns>JSON 字符串。</returns>
    public static string ToSystemTextJsonString(this object item, bool indented = true, bool ignoreNull = true)
    {
        return SystemTextJsonService.ToSystemTextJsonString(item, indented, ignoreNull);
    }

    /// <summary>
    /// 序列化
    /// </summary>
    /// <param name="item">要序列化的对象。</param>
    /// <param name="indented">是否缩进。</param>
    /// <param name="ignoreNull">是否忽略空值。</param>
    /// <returns>字节块。</returns>
    public static ByteBlock ToSystemTextJsonUtf8Bytes(this object item, bool indented = true, bool ignoreNull = true)
    {
        return SystemTextJsonService.ToSystemTextJsonUtf8Bytes(item, indented, ignoreNull);
    }
    /// <summary>
    /// 序列化为 JSON 元素。
    /// </summary>
    /// <param name="value">要序列化的对象。</param>
    /// <param name="options">序列化选项。</param>
    /// <returns>JSON 元素。</returns>
    public static JsonElement ToSystemTextJsonElement(this object? value, JsonSerializerOptions? options = null)
    {
        return SystemTextJsonService.ToSystemTextJsonElement(value, options);
    }

    /// <summary>
    /// 从 JSON 元素获取对象。
    /// </summary>
    /// <param name="element">JSON 元素。</param>
    /// <returns>对象。</returns>
    public static object? GetObjectFromJsonElement(this JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Undefined:
            case JsonValueKind.Null:
                return null;

            case JsonValueKind.True:
                return true;

            case JsonValueKind.False:
                return false;

            case JsonValueKind.String:
                {
                    var s = element.GetString();
                    return s;
                }

            case JsonValueKind.Number:
                {


                    if (element.TryGetInt64(out var l))
                        return l;

                    if (element.TryGetUInt64(out var ul))
                        return ul;

                    // 尽量保持整数
                    if (element.TryGetInt32(out var i))
                        return i;

                    // 高精度
                    if (element.TryGetDecimal(out var dec))
                        return dec;

                    // fallback
                    if (element.TryGetDouble(out var dbl))
                        return dbl;

                    return element.GetRawText();
                }

            case JsonValueKind.Array:
                {
                    var array = element.EnumerateArray();
                    using var list = new ValueListBuilder<object?>();

                    foreach (var item in array)
                    {
                        list.Add(GetObjectFromJsonElement(item));
                    }

                    return list.AsSpan().ToArray();
                }

            case JsonValueKind.Object:
                {
                    var obj = new Dictionary<string, object?>(StringComparer.Ordinal);

                    foreach (var prop in element.EnumerateObject())
                    {
                        obj[prop.Name] = GetObjectFromJsonElement(prop.Value);
                    }

                    return obj;
                }

            default:
                return element.GetRawText();
        }
    }
}
