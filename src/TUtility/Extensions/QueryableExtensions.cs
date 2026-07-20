//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TUtility.Extension;

/// <inheritdoc/>
public static class QueryableExtensions
{
    /// <summary>
    /// 分页查询
    /// </summary>
    /// <typeparam name="T">源类型。</typeparam>
    /// <typeparam name="T2">目标类型。</typeparam>
    /// <param name="list">数据列表</param>
    /// <param name="basePageInput">参数</param>
    /// <param name="selector">选择器。</param>
    /// <param name="count">总大小。</param>
    /// <returns>分页集合</returns>
    public static PagedList<T2> ToPagedList<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T, T2>(this IEnumerable<T> list, BasePageInput basePageInput, Func<T, T2> selector, int? count = null)
    {

        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(basePageInput);

        int pageIndex = Math.Max(1, basePageInput.Current);
        int pageSize = basePageInput.Size;
        var source = list as ICollection<T> ?? list.ToList();
        var num = count ?? source.Count;
        if (pageSize <= 0) pageSize = num > 0 ? num : 1;
        var pageCount = num == 0 ? 0 : (double)num / pageSize;
        int pageCountResult = (int)Math.Ceiling(pageCount);

        var result = pageCountResult == 0 || pageIndex > pageCountResult
            ? Enumerable.Empty<T>()
            : source.Sort(basePageInput.SortField).Skip((pageIndex - 1) * pageSize).Take(pageSize);
        var records = selector == null ? result.Cast<T2>().ToList() : result.Select(selector).ToList();
        return new PagedList<T2>
        {
            Current = pageIndex,
            Size = pageSize,
            Records = records,
            Total = num,
            Pages = pageCountResult,
            HasNextPages = pageIndex < pageCountResult,
            HasPrevPages = pageIndex - 1 > 0
        };
    }


    /// <summary>
    /// 分页查询
    /// </summary>
    /// <param name="list">数据列表</param>
    /// <param name="basePageInput">参数</param>
    /// <param name="count">总大小。</param>
    /// <returns>分页集合</returns>
    public static PagedList<T> ToPagedList<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(this IEnumerable<T> list, BasePageInput basePageInput, int? count = null)
    {

        ArgumentNullException.ThrowIfNull(list);
        ArgumentNullException.ThrowIfNull(basePageInput);

        int pageIndex = Math.Max(1, basePageInput.Current);
        int pageSize = basePageInput.Size;
        var source = list as ICollection<T> ?? list.ToList();
        var num = count ?? source.Count;
        if (pageSize <= 0) pageSize = num > 0 ? num : 1;
        var pageCount = num == 0 ? 0 : (double)num / pageSize;
        int pageCountResult = (int)Math.Ceiling(pageCount);

        var result = pageCountResult == 0 || pageIndex > pageCountResult
            ? Enumerable.Empty<T>()
            : source.Sort(basePageInput.SortField).Skip((pageIndex - 1) * pageSize).Take(pageSize);
        var records = result.ToList();
        return new PagedList<T>
        {
            Current = pageIndex,
            Size = pageSize,
            Records = records,
            Total = num,
            Pages = pageCountResult,
            HasNextPages = pageIndex < pageCountResult,
            HasPrevPages = pageIndex - 1 > 0
        };
    }
}
