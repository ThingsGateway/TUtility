using System.Collections.Concurrent;

using TUtility;

namespace System.Collections.Generic;

/// <summary>
/// 队列帮助类。
/// 提供队列操作的扩展方法。
/// </summary>
public static class QueueHelper
{
    /// <summary>
    /// 从队列中出队所有元素并转换为数组。
    /// </summary>
    /// <typeparam name="T">元素类型。</typeparam>
    /// <param name="item">多生产者单消费者队列。</param>
    /// <param name="count">数量</param>
    /// <returns>出队的元素数组。</returns>
    public static T[] ToArrayWithDequeue<T>(this UltraMpscQueue<T> item, out int count)
    {
        count = 0;
        if (item?.IsEmpty != false) return Array.Empty<T>();
        var ct = item.Count;

        T[] _memory = new T[ct];
        count = item.DrainArray(_memory);
        return _memory;
    }
    /// <summary>
    /// 从队列中出队所有元素并转换为数组。
    /// </summary>
    /// <typeparam name="T">元素类型。</typeparam>
    /// <param name="item">多生产者单消费者队列。</param>
    /// <returns>出队的元素数组。</returns>
    public static Memory<T> ToMemoryWithDequeue<T>(this UltraMpscQueue<T> item)
    {
        if (item?.IsEmpty != false) return Array.Empty<T>();
        var ct = item.Count;

        T[] _memory = new T[ct];
        var count = item.DrainArray(_memory);
        return _memory.AsMemory().Slice(0, count);
    }
    /// <summary>从队列里面获取指定个数元素</summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="collection">消费集合</param>
    /// <param name="count">元素个数</param>
    /// <returns></returns>
    public static IEnumerable<T> Take<T>(this Queue<T> collection, Int32 count)
    {
        if (collection == null) yield break;

        while (count-- > 0 && collection.Count > 0)
        {
            yield return collection.Dequeue();
        }
    }

    /// <summary>从消费集合里面获取指定个数元素</summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="collection">消费集合</param>
    /// <param name="count">元素个数</param>
    /// <returns></returns>
    public static IEnumerable<T> Take<T>(this IProducerConsumerCollection<T> collection, Int32 count)
    {
        if (collection == null) yield break;

        while (count-- > 0 && collection.TryTake(out var item))
        {
            yield return item;
        }
    }




    /// <summary>
    /// 批量出队
    /// </summary>
    public static List<T> ToListWithDequeue<T>(this ConcurrentQueue<T> values, int maxCount = 0)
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
        while (maxCount-- > 0 && values.TryDequeue(out var result))
        {
            list.Add(result);
        }
        return list;
    }


#if NETFRAMEWORK || NETSTANDARD2_0
    public static bool TryDequeue<T>(this Queue<T> queue, [MaybeNullWhen(false)] out T result)
    {
        try
        {
            if (queue.Count > 0)
            {
                result = queue.Dequeue();
                return true;
            }
            result = default;
            return false;
        }
        catch (Exception)
        {
            result = default;
            return false;
        }
    }



#endif
    /// <summary>
    /// 队列扩展方法。
    /// </summary>
    extension<T>(Queue<T> queue)
    {
        /// <summary>
        /// 获取队列是否为空。
        /// </summary>
        public bool IsEmpty
        {
            get => queue.Count == 0;
        }
    }
}