using BenchmarkDotNet.Attributes;

namespace TUtility.Benchmark;

/// <summary>
/// 测量无阻塞字典顺序增长时的扩容耗时与累计托管分配。
/// </summary>
[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 7)]
public class NonBlockingDictionaryGrowthBenchmarks
{
    /// <summary>
    /// 获取单次基准写入的元素数量。
    /// </summary>
    [Params(1_000_000)]
    public int Count { get; set; }

    /// <summary>
    /// 从空表开始顺序写入整数键，覆盖完整的自动扩容路径。
    /// </summary>
    /// <returns>写入完成后的元素数量。</returns>
    [Benchmark]
    public int AddSequentialKeys()
    {
        var dictionary = new System.Collections.Concurrent.NonBlockingDictionary<int, int>();
        for (var key = 0; key < Count; key++)
        {
            dictionary[key] = key;
        }

        return dictionary.Count;
    }
}
