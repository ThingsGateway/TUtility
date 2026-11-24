

namespace TUtility;

/// <summary>
/// 全局分页查询输入参数
/// </summary>
public class BasePageInput : BaseInput
{
    /// <summary>
    /// 当前页码
    /// </summary>
    public virtual int Current { get; set; } = 1;

    /// <summary>
    /// 每页条数
    /// </summary>
    public virtual int Size { get; set; } = 10;

}
