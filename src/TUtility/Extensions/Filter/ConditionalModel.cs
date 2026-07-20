//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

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