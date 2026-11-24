using System.Collections.Concurrent;

namespace TUtility.DictionaryExtensions;

/// <summary>并发字典扩展</summary>
public static class DictionaryHelper
{

    /// <summary>
    /// 根据指定的一组 key，批量从字典中筛选对应的键值对。
    /// </summary>
    /// <typeparam name="TKey">字典键类型</typeparam>
    /// <typeparam name="TValue">字典值类型</typeparam>
    /// <param name="dictionary">源字典</param>
    /// <param name="keys">要筛选的 key 集合</param>
    /// <returns>匹配到的键值对序列</returns>
    public static IEnumerable<KeyValuePair<TKey, TValue>> FilterByKeys<TKey, TValue>(
        this IDictionary<TKey, TValue> dictionary,
        IEnumerable<TKey> keys)
    {
        if (keys == null) yield break;
        foreach (var key in keys)
        {
            if (dictionary.TryGetValue(key, out var value))
            {
                yield return new KeyValuePair<TKey, TValue>(key, value);
            }
        }
    }

    /// <summary>
    /// 批量出队
    /// </summary>
    public static List<T> ToListWithDequeue<TKEY, T>(this NonBlockingDictionary<TKEY, T> values, int maxCount = 0) where TKEY : notnull
    {
        if (maxCount <= 0)
        {
            maxCount = values.Count;
        }
        else
        {
            maxCount = Math.Min(maxCount, values.Count);
        }

        var list = new List<T>(maxCount);
        if (maxCount == 0) return list;
        var keys = values.Keys;
        foreach (var key in keys)
        {
            if (maxCount-- <= 0) break;
            if (values.TryRemove(key, out var result))
            {
                list.Add(result);
            }
        }
        return list;
    }

    /// <summary>
    /// 批量出队
    /// </summary>
    public static Dictionary<TKEY, T> ToDictWithDequeue<TKEY, T>(this NonBlockingDictionary<TKEY, T> values, int maxCount = 0) where TKEY : notnull
    {
        if (maxCount <= 0)
        {
            maxCount = values.Count;
        }
        else
        {
            maxCount = Math.Min(maxCount, values.Count);
        }

        var dict = new Dictionary<TKEY, T>(maxCount);

        if (maxCount == 0) return dict;

        var keys = values.Keys;
        foreach (var key in keys)
        {
            if (maxCount-- <= 0) break;
            if (values.TryRemove(key, out var result))
            {
                dict.Add(key, result);
            }
        }
        return dict;
    }

    /// <summary>
    /// 批量出队
    /// </summary>
    public static IEnumerable<KeyValuePair<TKEY, T>> ToIEnumerableKVWithDequeue<TKEY, T>(this NonBlockingDictionary<TKEY, T> values, int maxCount = 0) where TKEY : notnull
    {
        if (values.IsEmpty) yield break;

        if (maxCount <= 0)
        {
            maxCount = values.Count;
        }
        else
        {
            maxCount = Math.Min(maxCount, values.Count);
        }

        var keys = values.Keys;
        foreach (var key in keys)
        {
            if (maxCount-- <= 0) break;
            if (values.TryRemove(key, out var result))
            {
                yield return new(key, result);
            }
        }
    }


}