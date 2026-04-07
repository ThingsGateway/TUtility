//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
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

        int _PageIndex = basePageInput.Current;
        int _PageSize = basePageInput.Size;
#pragma warning disable CA1851 // “IEnumerable”集合可能的多个枚举
        var num = count ?? (list is ICollection<T> values ? values.Count : list.Count());
        if (_PageSize <= 0) _PageSize = num;
        var pageConut = (double)num / _PageSize;
        int PageConut = (int)Math.Ceiling(pageConut);

        var result = list.Sort(basePageInput.SortField);
#pragma warning restore CA1851 // “IEnumerable”集合可能的多个枚举
        if (PageConut >= _PageIndex)
        {
            result = result.Skip((_PageIndex - 1) * _PageSize).Take(_PageSize);
        }
        var records = selector == null ? result.Cast<T2>().ToList() : result.Select(selector).ToList();
        return new PagedList<T2>
        {
            Current = _PageIndex,
            Size = _PageSize,
            Records = records,
            Total = num,
            Pages = PageConut,
            HasNextPages = _PageIndex < PageConut,
            HasPrevPages = _PageIndex - 1 > 0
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

        int _PageIndex = basePageInput.Current;
        int _PageSize = basePageInput.Size;
#pragma warning disable CA1851 // “IEnumerable”集合可能的多个枚举
        var num = count ?? (list is ICollection<T> values ? values.Count : list.Count());
        if (_PageSize <= 0) _PageSize = num;
        var pageConut = (double)num / _PageSize;
        int PageConut = (int)Math.Ceiling(pageConut);

        var result = list.Sort(basePageInput.SortField);
#pragma warning restore CA1851 // “IEnumerable”集合可能的多个枚举
        if (PageConut >= _PageIndex)
        {
            result = result.Skip((_PageIndex - 1) * _PageSize).Take(_PageSize);
        }
        var records = result.ToList();
        return new PagedList<T>
        {
            Current = _PageIndex,
            Size = _PageSize,
            Records = records,
            Total = num,
            Pages = PageConut,
            HasNextPages = _PageIndex < PageConut,
            HasPrevPages = _PageIndex - 1 > 0
        };
    }
}
