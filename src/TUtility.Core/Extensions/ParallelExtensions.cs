
#if NET6_0_OR_GREATER

using System.Collections.Concurrent;

namespace TUtility.Extension;


/// <summary>
/// 提供对 IEnumerable 的并行操作扩展方法
/// </summary>
public static class ParallelExtensions
{
    /// <summary>
    /// 使用默认的并行设置执行指定的操作
    /// </summary>
    /// <typeparam name="T">集合元素类型</typeparam>
    /// <param name="source">要操作的集合</param>
    /// <param name="body">要执行的操作</param>
    public static void ParallelForEach<T>(this IEnumerable<T> source, Action<T> body)
    {
        ParallelOptions options = new();
        options.MaxDegreeOfParallelism = Environment.ProcessorCount;
        // 使用 Parallel.ForEach 执行指定的操作
        Parallel.ForEach(source, options, (variable) => body(variable));
    }

    /// <summary>
    /// 使用默认的并行设置执行指定的操作
    /// </summary>
    /// <typeparam name="T">集合元素类型</typeparam>
    /// <param name="source">要操作的集合</param>
    /// <param name="body">要执行的操作</param>
    public static void ParallelForEach<T>(this IEnumerable<T> source, Action<T, ParallelLoopState, long> body)
    {
        ParallelOptions options = new();
        options.MaxDegreeOfParallelism = Environment.ProcessorCount;
        // 使用 Parallel.ForEach 执行指定的操作
        Parallel.ForEach(source, options, (variable, state, index) => body(variable, state, index));
    }

    /// <summary>
    /// 执行指定的操作，并指定最大并行度
    /// </summary>
    /// <typeparam name="T">集合元素类型</typeparam>
    /// <param name="source">要操作的集合</param>
    /// <param name="body">要执行的操作</param>
    /// <param name="parallelCount">最大并行度</param>
    public static void ParallelForEach<T>(this IEnumerable<T> source, Action<T> body, int parallelCount)
    {
        // 创建并行操作的选项对象，设置最大并行度为指定的值
        var options = new ParallelOptions();
        options.MaxDegreeOfParallelism = parallelCount == 0 ? 1 : parallelCount;
        // 使用 Parallel.ForEach 执行指定的操作
        Parallel.ForEach(source, options, variable => body(variable));
    }

    /// <summary>
    /// 使用默认的并行设置执行指定的操作（Partitioner 分区）
    /// </summary>
    public static void ParallelForEachStreamed<T>(this IEnumerable<T> source, Action<T> body)
    {
        var partitioner = Partitioner.Create<T>(source, EnumerablePartitionerOptions.NoBuffering);
        Parallel.ForEach(partitioner, new ParallelOptions
        {
            MaxDegreeOfParallelism = Environment.ProcessorCount
        }, body);
    }

    /// <summary>
    /// 使用默认的并行设置执行指定的操作（带索引和 LoopState，Partitioner 分区）
    /// </summary>
    public static void ParallelForEachStreamed<T>(this IEnumerable<T> source, Action<T, ParallelLoopState, long> body)
    {
        var partitioner = Partitioner.Create<T>(source, EnumerablePartitionerOptions.NoBuffering);
        Parallel.ForEach(partitioner, new ParallelOptions
        {
            MaxDegreeOfParallelism = Environment.ProcessorCount
        }, (item, state, index) => body(item, state, index));
    }

    /// <summary>
    /// 执行指定的操作，并指定最大并行度（Partitioner 分区）
    /// </summary>
    public static void ParallelForEachStreamed<T>(this IEnumerable<T> source, Action<T> body, int parallelCount)
    {
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = parallelCount <= 0 ? 1 : parallelCount
        };

        var partitioner = Partitioner.Create<T>(source, EnumerablePartitionerOptions.NoBuffering);
        Parallel.ForEach(partitioner, options, body);
    }

    /// <summary>
    /// 异步执行指定的操作，并指定最大并行度和取消标志
    /// </summary>
    /// <typeparam name="T">集合元素类型</typeparam>
    /// <param name="source">要操作的集合</param>
    /// <param name="body">异步执行的操作</param>
    /// <param name="parallelCount">最大并行度</param>
    /// <param name="cancellationToken">取消操作的标志</param>
    /// <returns>表示异步操作的任务</returns>
    public static Task ParallelForEachAsync<T>(this IEnumerable<T> source, Func<T, CancellationToken, ValueTask> body, int parallelCount, CancellationToken cancellationToken = default)
    {
        // 创建并行操作的选项对象，设置最大并行度和取消标志
        var options = new ParallelOptions();
        options.CancellationToken = cancellationToken;
        options.MaxDegreeOfParallelism = parallelCount == 0 ? 1 : parallelCount;
        // 使用 Parallel.ForEachAsync 异步执行指定的操作，并返回表示异步操作的任务
        return Parallel.ForEachAsync(source, options, body);
    }
    /// <summary>
    /// 异步执行指定的操作，并指定最大并行度和取消标志
    /// </summary>
    /// <typeparam name="T">集合元素类型</typeparam>
    /// <param name="source">要操作的集合</param>
    /// <param name="body">异步执行的操作</param>
    /// <param name="cancellationToken">取消操作的标志</param>
    /// <returns>表示异步操作的任务</returns>
    public static Task ParallelForEachAsync<T>(this IEnumerable<T> source, Func<T, CancellationToken, ValueTask> body, CancellationToken cancellationToken = default)
    {
        return ParallelForEachAsync(source, body, Environment.ProcessorCount, cancellationToken);
    }
}

#endif