//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TUtility;

/// <summary>
/// 全局查询输入参数
/// </summary>
public class BaseInput
{
    /// <summary>
    /// 排序字段,格式：字段1 asc|desc ,字段2 asc|desc ,
    /// </summary>
    public virtual List<string> SortField { get; set; } = new List<string>();

    /// <summary>条件模型</summary>
    public ConditionalModel ConditionalModel { get; set; }
}
