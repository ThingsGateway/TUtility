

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
        var knownCount = count;
        if (!knownCount.HasValue && list.TryGetNonEnumeratedCount(out var sourceCount))
            knownCount = sourceCount;

        List<T2> records;
        int num;
        if (knownCount.HasValue)
        {
            num = knownCount.Value;
            if (pageSize <= 0) pageSize = num > 0 ? num : 1;
            var skip = (long)(pageIndex - 1) * pageSize;
            var page = skip >= num
                ? Enumerable.Empty<T>()
                : list.Sort(basePageInput.SortField).Skip((int)skip).Take(pageSize);
            records = selector == null ? page.Cast<T2>().ToList() : page.Select(selector).ToList();
        }
        else
        {
            num = 0;
            records = new();
            var skip = (long)(pageIndex - 1) * pageSize;
            foreach (var item in list.Sort(basePageInput.SortField))
            {
                if (pageSize <= 0 ? pageIndex == 1 : num >= skip && records.Count < pageSize)
                    records.Add(selector == null ? (T2)(object)item! : selector(item));
                num = checked(num + 1);
            }
        }

        if (pageSize <= 0) pageSize = num > 0 ? num : 1;
        var pageCount = num == 0 ? 0 : (double)num / pageSize;
        int pageCountResult = (int)Math.Ceiling(pageCount);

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
    /// <remarks>已知总数时读取当前页即停止；未知总数时单次遍历计数并收集当前页，显式排序仍由排序器维护候选缓冲。</remarks>
    public static PagedList<T> ToPagedList<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(this IEnumerable<T> list, BasePageInput basePageInput, int? count = null)
    {

        return list.ToPagedList(basePageInput, static item => item, count);
    }
}
