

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
