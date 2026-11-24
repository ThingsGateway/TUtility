

namespace TUtility;

/// <summary>
/// 分页泛型集合
/// </summary>
/// <typeparam name="TEntity"></typeparam>
public class PagedList<TEntity>
{
    /// <summary>
    /// 页码
    /// </summary>
    public int Current { get; set; }

    /// <summary>
    /// 是否有下一页
    /// </summary>
    public bool HasNextPages { get; set; }

    /// <summary>
    /// 是否有上一页
    /// </summary>
    public bool HasPrevPages { get; set; }

    /// <summary>
    /// 总页数
    /// </summary>
    public int Pages { get; set; }

    /// <summary>
    /// 当前页集合
    /// </summary>
    [NotNull]
    public List<TEntity> Records { get; set; } = new();

    /// <summary>
    /// 数量
    /// </summary>
    public int Size { get; set; }

    /// <summary>
    /// 总条数
    /// </summary>
    public int Total { get; set; }
}
