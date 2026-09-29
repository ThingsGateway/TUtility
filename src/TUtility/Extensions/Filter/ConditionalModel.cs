

using System.Text.Json.Serialization;

namespace TUtility.Extension;

/// <summary>
/// 条件模型。
/// </summary>
public class ConditionalModel
{
    /// <summary>
    /// 初始化条件模型。
    /// </summary>
    public ConditionalModel()
    {
        this.ConditionalType = ConditionalType.Equal;
    }
    /// <summary>字段名</summary>
    public string FieldName { get; set; }
    /// <summary>字段值</summary>
    public object FieldValue { get; set; }

    /// <summary>条件类型</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<ConditionalType>))]
    public ConditionalType ConditionalType { get; set; }

    /// <summary>连接类型</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<WhereType>))]
    public WhereType WhereType { get; set; }

    /// <summary>子条件列表</summary>
    public List<ConditionalModel> ConditionalModels { get; set; } = [];
}