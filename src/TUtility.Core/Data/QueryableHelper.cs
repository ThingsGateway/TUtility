

using TUtility.LinqExtension;

namespace TUtility
{
    /// <summary>
    /// 查询
    /// </summary>
    public static class QueryableHelper
    {
        /// <summary>
        /// 设置排序和动态筛选
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <param name="query"></param>
        /// <param name="input"></param>
        /// <returns></returns>
        public static IEnumerable<T> GetDynamicQueryable<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(this IEnumerable<T> query, BaseInput input) where T : class
        {
            if (input == null)
                return query;
            return query.Sort(input.SortField).GetDynamicFilter(input);
        }

        /// <summary>只应用动态筛选，排序由随后调用的分页器统一执行。</summary>
        public static IEnumerable<T> GetDynamicFilter<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(this IEnumerable<T> query, BaseInput input) where T : class
        {
            return input == null ? query : query.WhereIF(input.ConditionalModel != null, input.ConditionalModel?.GetFilterFunc<T>()!);
        }
    }
}
