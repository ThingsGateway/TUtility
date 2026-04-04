using System.Runtime.CompilerServices;

namespace TUtility.LinqExtension;

/// <summary>
/// Linq 帮助类。
/// </summary>
public static class LinqHelper
{
#if NET8_0
    /// <summary>
    /// 将异步可枚举集合转换为列表。
    /// </summary>
    /// <typeparam name="TSource">元素类型。</typeparam>
    /// <param name="source">异步可枚举集合。</param>
    /// <param name="cancellationToken">取消令牌。</param>
    /// <returns>列表。</returns>
    public static ValueTask<List<TSource>> ToListAsync<TSource>(
            this IAsyncEnumerable<TSource> source,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);

        return Impl(source.WithCancellation(cancellationToken));

        static async ValueTask<List<TSource>> Impl(
            ConfiguredCancelableAsyncEnumerable<TSource> source)
        {
            List<TSource> list = [];
            await foreach (TSource element in source)
            {
                list.Add(element);
            }

            return list;
        }
    }
#endif
    #region IEnumerableT

    /// <summary>
    /// 循环遍历每个元素，执行异步动作
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="values">要遍历的集合</param>
    /// <param name="func">对每个元素执行的异步操作</param>
    /// <returns>返回原始集合</returns>
    public static async Task<IEnumerable<T>> ForEachAsync<T>(this IEnumerable<T> values, Func<T, Task> func)
    {
        // 遍历集合中的每个元素
        foreach (var item in values)
        {
            // 执行指定的异步操作
            await func.Invoke(item).ConfigureAwait(false);
        }

        // 返回原始集合
        return values;
    }
    #endregion

    /// <summary>
    /// 条件过滤。
    /// </summary>
    /// <typeparam name="T">元素类型。</typeparam>
    /// <param name="thisValue">集合。</param>
    /// <param name="isOk">是否执行过滤。</param>
    /// <param name="predicate">过滤条件。</param>
    /// <returns>过滤后的集合。</returns>
    public static IEnumerable<T> WhereIF<T>(this IEnumerable<T> thisValue, bool isOk, Func<T, bool> predicate)
    {
        if (isOk)
        {
            return thisValue.Where(predicate);
        }
        else
        {
            return thisValue;
        }
    }


    /// <summary>
    /// 将序列分批，每批固定数量
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"></exception>
    public static IEnumerable<List<T>> Batch<T>(this IEnumerable<T> source, int batchSize)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);

        List<T> batch = new List<T>(batchSize);
        foreach (var item in source)
        {
            batch.Add(item);
            if (batch.Count >= batchSize)
            {
                yield return batch;
                batch = new List<T>(batchSize);
            }
        }

        // 剩余不足 batchSize 的最后一批
        if (batch.Count > 0)
            yield return batch;
    }

    /// <inheritdoc/>
    public static ICollection<T> AddIF<T>(this ICollection<T> thisValue, bool isOk, Func<T> predicate)
    {
        if (isOk)
        {
            thisValue.Add(predicate());
        }

        return thisValue;
    }

    /// <inheritdoc/>
    public static void RemoveWhere<T>(this ICollection<T> @this, Func<T, bool> @where)
    {
        var del = new List<T>();
        foreach (var obj in @this.Where(where))
        {
            del.Add(obj);
        }
        foreach (var obj in del)
        {
            @this.Remove(obj);
        }
    }
    /// <inheritdoc/>
    public static IEnumerable<T> WhereIf<T>(this IEnumerable<T> thisValue, bool isOk, Func<T, bool> predicate)
    {
        if (isOk)
        {
            thisValue = thisValue.Where(predicate);
        }
        return thisValue;
    }

    /// <inheritdoc/>
    public static void AddRange<TKey, TItem>(this Dictionary<TKey, TItem> @this, IEnumerable<KeyValuePair<TKey, TItem>> values) where TKey : notnull
    {
        foreach (var value in values)
        {
            @this.TryAdd(value.Key, value.Value);
        }
    }

    /// <inheritdoc/>
    public static void AddRange<T>(this ICollection<T> @this, IEnumerable<T> values)
    {
        foreach (T value in values)
        {
            @this.Add(value);
        }
    }

}