using System.Collections.Concurrent;

using Xunit;

namespace TUtility.Test.CommonTest;

public class NonBlockingDictionaryTests
{
    /// <summary>
    /// 覆盖 59 和 127 槽位表中互不冲突的起始位置，使容量测试不受探测链扩容干扰。
    /// </summary>
    private static readonly int[] DistinctSmallTableKeys =
    [
        1, 2, 3, 4, 5, 6, 7, 16, 17, 18, 19, 20, 40, 41, 56, 57,
        58, 59, 80, 81, 96, 97, 98, 99, 120, 121, 128, 129, 130, 133, 134, 135,
        137, 144, 145, 146, 147, 158, 168, 169, 192,
    ];

    /// <summary>
    /// 强制所有键共享哈希值，用于验证线性探测在极端碰撞下仍保持完整覆盖和数据正确性。
    /// </summary>
    private sealed class ConstantHashComparer<T> : IEqualityComparer<T> where T : notnull
    {
        /// <summary>
        /// 使用类型默认比较器判断碰撞键是否实际相等。
        /// </summary>
        public bool Equals(T? x, T? y) => EqualityComparer<T>.Default.Equals(x, y);

        /// <summary>
        /// 为所有键返回同一个哈希值以构造最长探测链。
        /// </summary>
        public int GetHashCode(T obj) => 1;
    }

    #region Constructor

    [Fact]
    public void Constructor_Default_ShouldCreateEmpty()
    {
        var dict = new NonBlockingDictionary<string, int>();
        Assert.Empty(dict);
    }

    [Fact]
    public void Constructor_WithCapacity_ShouldCreateEmpty()
    {
        var dict = new NonBlockingDictionary<string, int>(1, 16);
        Assert.Empty(dict);
    }

    /// <summary>
    /// 验证显式容量仅按表的拥挤阈值预留空间，避免初始化时产生双倍冗余。
    /// </summary>
    [Fact]
    public void Constructor_WithCapacity_ShouldUseCrowdingThreshold()
    {
        var dict = new NonBlockingDictionary<int, int>(1, 40);

        Assert.Equal(59, GetTableCapacity(dict));
    }

    [Fact]
    public void Constructor_WithComparer_ShouldUseComparer()
    {
        var dict = new NonBlockingDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        dict["Key"] = 1;
        Assert.Equal(1, dict["key"]);
    }

    #endregion

    #region Indexer

    [Fact]
    public void Indexer_Get_ExistingKey_ShouldReturnValue()
    {
        var dict = new NonBlockingDictionary<string, int>();
        dict["key"] = 42;
        Assert.Equal(42, dict["key"]);
    }

    [Fact]
    public void Indexer_Get_MissingKey_ShouldThrow()
    {
        var dict = new NonBlockingDictionary<string, int>();
        Assert.Throws<KeyNotFoundException>(() => dict["missing"]);
    }

    [Fact]
    public void Indexer_Set_NewKey_ShouldAdd()
    {
        var dict = new NonBlockingDictionary<string, int>();
        dict["key"] = 1;
        Assert.Single(dict);
        Assert.Equal(1, dict["key"]);
    }

    [Fact]
    public void Indexer_Set_ExistingKey_ShouldUpdate()
    {
        var dict = new NonBlockingDictionary<string, int>();
        dict["key"] = 1;
        dict["key"] = 2;
        Assert.Equal(2, dict["key"]);
        Assert.Single(dict);
    }

    #endregion

    #region TryGetValue

    [Fact]
    public void TryGetValue_ExistingKey_ShouldReturnTrueAndValue()
    {
        var dict = new NonBlockingDictionary<string, int>();
        dict["key"] = 42;
        var found = dict.TryGetValue("key", out var value);
        Assert.True(found);
        Assert.Equal(42, value);
    }

    [Fact]
    public void TryGetValue_MissingKey_ShouldReturnFalse()
    {
        var dict = new NonBlockingDictionary<string, int>();
        var found = dict.TryGetValue("missing", out var value);
        Assert.False(found);
        Assert.Equal(default, value);
    }

    /// <summary>连续查找长整型键时只读取已存引用，分配量不随查找次数增长。</summary>
    [Fact]
    public void TryGetValue_WithLongKeys_ShouldNotAllocatePerLookup()
    {
        const int count = 4096;
        var dict = new NonBlockingDictionary<long, string>();
        for (long key = 0; key < count; key++) dict[key] = "value";
        for (long key = 0; key < count; key++) dict.TryGetValue(key, out _);

        var hits = 0;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (long key = 0; key < count; key++)
        {
            if (dict.TryGetValue(key, out var value) && value == "value") hits++;
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(count, hits);
        Assert.InRange(allocated, 0, 1024);
    }

    /// <summary>长整型键快照保留零键和所有条目，分配预算仅容纳每轮固定的枚举器。</summary>
    [Fact]
    public void Enumeration_WithLongKeys_ShouldNotAllocatePerEntry()
    {
        const int count = 4096;
        const int iterations = 8;
        var dict = new NonBlockingDictionary<long, string>();
        for (long key = 0; key < count; key++) dict[key] = "value";
        foreach (var pair in dict) _ = pair.Key;

        long sum = 0;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var iteration = 0; iteration < iterations; iteration++)
        {
            foreach (var pair in dict) sum += pair.Key;
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal((long)count * (count - 1) / 2 * iterations, sum);
        Assert.InRange(allocated, 0, 4096);
    }

    /// <summary>泛型读写及构造入口拒绝空引用键，键类型优化不改变参数校验。</summary>
    [Fact]
    public void GenericOperations_WithNullReferenceKeys_ShouldThrow()
    {
        var dict = new NonBlockingDictionary<string, string>();
        var invalidPairs = new[] { new KeyValuePair<string, string>(null!, "value") };
        Action[] operations =
        [
            () => _ = new NonBlockingDictionary<string, string>(invalidPairs),
            () => _ = new NonBlockingDictionary<string, string>(1, invalidPairs, null),
            () => dict.TryAdd(null!, "value"),
            () => dict.ContainsKey(null!),
            () => dict.TryRemove(null!, out _),
            () => dict.TryRemove(invalidPairs[0]),
            () => dict.TryGetValue(null!, out _),
            () => dict.TryUpdate(null!, "value", "previous"),
            () => _ = dict[null!],
            () => dict[null!] = "value",
            () => dict.GetOrAdd(null!, static _ => "value"),
            () => dict.GetOrAdd(null!, static (_, value) => value, "value"),
            () => dict.GetOrAdd(null!, "value"),
            () => dict.AddOrUpdate(null!, static (_, value) => value, static (_, _, value) => value, "value"),
            () => dict.AddOrUpdate(null!, static _ => "value", static (_, _) => "value"),
            () => dict.AddOrUpdate(null!, "value", static (_, _) => "value"),
        ];

        foreach (var operation in operations)
            Assert.Throws<ArgumentNullException>(operation);
        Assert.Empty(dict);
    }

    /// <summary>数值和采集结果的公开读取及快照共用还原路径，读取已存值不应逐项装箱。</summary>
    [Fact]
    public void ValueTypeReads_ShouldOnlyAllocateEnumerators()
    {
        AssertValueReadsAllocateOnlyEnumerators(123L);
        AssertValueReadsAllocateOnlyEnumerators(123m);
        AssertValueReadsAllocateOnlyEnumerators(default(OperResult));
    }

    /// <summary>非原子结构值更新只分配必要的存储包装，不额外装箱默认值。</summary>
    [Fact]
    public void DecimalUpdates_ShouldOnlyAllocateStoredValues()
    {
        const int count = 1024;
        var dict = new NonBlockingDictionary<long, decimal>();
        for (var key = 0; key < count; key++) dict[key] = 1m;

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var key = 0; key < count; key++) dict[key] = 2m;
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(2m, dict[count - 1]);
        Assert.InRange(allocated, 0, count * 48L);
    }

    /// <summary>可空结构值继续区分不存在和已存空值，并支持泛型与非泛型读写、条件更新及删除。</summary>
    [Fact]
    public void NullableValues_ShouldPreserveNullAcrossOperations()
    {
        var dict = new NonBlockingDictionary<long, long?>();
        dict[0] = null;
        dict[1] = 23;

        Assert.True(dict.TryGetValue(0, out var value));
        Assert.Null(value);
        Assert.Null(dict.GetOrAdd(0, 99));
        Assert.True(dict.TryUpdate(0, 7, null));
        Assert.True(dict.TryUpdate(1, null, 23));
        System.Collections.IDictionary untyped = dict;
        untyped[2L] = null;
        untyped[3L] = 44L;

        var snapshot = dict.ToDictionary(static pair => pair.Key, static pair => pair.Value);
        Assert.Equal(4, snapshot.Count);
        Assert.Equal(7, snapshot[0]);
        Assert.Null(snapshot[1]);
        Assert.Null(snapshot[2]);
        Assert.Equal(44, snapshot[3]);
        Assert.True(dict.TryRemove(new KeyValuePair<long, long?>(1, null)));
        Assert.True(dict.TryRemove(0, out value));
        Assert.Equal(7, value);
        Assert.False(dict.TryGetValue(0, out _));

        System.Collections.IDictionary nonNullable = new NonBlockingDictionary<long, long>();
        Assert.Throws<ArgumentException>(() => nonNullable[0L] = null);
        Assert.Throws<ArgumentException>(() => nonNullable.Add(0L, null));
        Assert.Empty(nonNullable);
    }

    /// <summary>并发累加同时覆盖原子整数原地更新与非原子结构值替换，不能丢失成功的更新。</summary>
    [Fact]
    public async Task ConcurrentValueUpdates_ShouldPreserveAtomicAndNonAtomicValues()
    {
        const int workerCount = 4;
        const int iterations = 2000;
        var atomic = new NonBlockingDictionary<long, long>();
        var nonAtomic = new NonBlockingDictionary<long, decimal>();
        atomic[0] = 0;
        nonAtomic[0] = 0;
        var workers = Enumerable.Range(0, workerCount).Select(_ => Task.Run(() =>
        {
            for (var iteration = 0; iteration < iterations; iteration++)
            {
                atomic.AddOrUpdate(0, 1, static (_, value) => value + 1);
                nonAtomic.AddOrUpdate(0, 1, static (_, value) => value + 1);
            }
        }, TestContext.Current.CancellationToken)).ToArray();

        await Task.WhenAll(workers);

        Assert.Equal(workerCount * iterations, atomic[0]);
        Assert.Equal(workerCount * iterations, nonAtomic[0]);
    }

    #endregion

    #region TryAdd

    [Fact]
    public void TryAdd_NewKey_ShouldReturnTrue()
    {
        var dict = new NonBlockingDictionary<string, int>();
        var result = dict.TryAdd("key", 1);
        Assert.True(result);
        Assert.Equal(1, dict["key"]);
    }

    [Fact]
    public void TryAdd_DuplicateKey_ShouldReturnFalse()
    {
        var dict = new NonBlockingDictionary<string, int>();
        dict.TryAdd("key", 1);
        var result = dict.TryAdd("key", 2);
        Assert.False(result);
        Assert.Equal(1, dict["key"]);
    }

    #endregion

    #region ContainsKey

    [Fact]
    public void ContainsKey_ExistingKey_ShouldReturnTrue()
    {
        var dict = new NonBlockingDictionary<string, int>();
        dict["key"] = 1;
        Assert.True(dict.ContainsKey("key"));
    }

    [Fact]
    public void ContainsKey_MissingKey_ShouldReturnFalse()
    {
        var dict = new NonBlockingDictionary<string, int>();
        Assert.False(dict.ContainsKey("missing"));
    }

    #endregion

    #region Remove

    [Fact]
    public void Remove_ExistingKey_ShouldReturnTrue()
    {
        var dict = new NonBlockingDictionary<string, int>();
        dict["key"] = 1;
        var result = dict.TryRemove("key", out var value);
        Assert.True(result);
        Assert.Equal(1, value);
        Assert.False(dict.ContainsKey("key"));
    }

    [Fact]
    public void Remove_MissingKey_ShouldReturnFalse()
    {
        var dict = new NonBlockingDictionary<string, int>();
        var result = dict.TryRemove("missing", out _);
        Assert.False(result);
    }

    #endregion

    #region Count

    [Fact]
    public void Count_Empty_ShouldBeZero()
    {
        var dict = new NonBlockingDictionary<string, int>();
        Assert.Empty(dict);
    }

    [Fact]
    public void Count_AfterAdd_ShouldIncrease()
    {
        var dict = new NonBlockingDictionary<string, int>();
        dict["a"] = 1;
        dict["b"] = 2;
        Assert.Equal(2, dict.Count);
    }

    [Fact]
    public void Count_AfterRemove_ShouldDecrease()
    {
        var dict = new NonBlockingDictionary<string, int>();
        dict["a"] = 1;
        dict["b"] = 2;
        dict.TryRemove("a", out _);
        Assert.Single(dict);
    }

    #endregion

    #region Resize

    /// <summary>
    /// 验证墓碑槽位导致拥挤时只整理当前表，不把少量存活元素误判为扩容需求。
    /// </summary>
    [Fact]
    public void Resize_WithMostlyDeletedSlots_ShouldKeepCapacity()
    {
        var dict = new NonBlockingDictionary<int, int>(1, 40);

        foreach (var key in DistinctSmallTableKeys[..40])
        {
            Assert.True(dict.TryAdd(key, key));
        }

        foreach (var key in DistinctSmallTableKeys[8..40])
        {
            Assert.True(dict.TryRemove(key, out _));
        }

        Assert.True(dict.TryAdd(DistinctSmallTableKeys[40], DistinctSmallTableKeys[40]));
        _ = dict.ToArray();

        Assert.Equal(59, GetTableCapacity(dict));
        Assert.Equal(9, dict.Count);
        foreach (var key in DistinctSmallTableKeys[..8])
        {
            Assert.Equal(key, dict[key]);
        }
        Assert.Equal(DistinctSmallTableKeys[40], dict[DistinctSmallTableKeys[40]]);
    }

    /// <summary>
    /// 验证存活元素达到拥挤阈值时仍扩充表容量，保证后续写入具有足够探测空间。
    /// </summary>
    [Fact]
    public void Resize_WithLiveEntriesAtThreshold_ShouldGrow()
    {
        const int entryCount = 41;
        var dict = new NonBlockingDictionary<int, int>(1, 40);

        foreach (var key in DistinctSmallTableKeys[..entryCount])
        {
            Assert.True(dict.TryAdd(key, key));
        }
        _ = dict.ToArray();

        Assert.Equal(127, GetTableCapacity(dict));
        Assert.Equal(entryCount, dict.Count);
    }

    /// <summary>
    /// 验证大容量表由固定大小槽位段组成，且最后一段只分配实际需要的槽位。
    /// </summary>
    [Fact]
    public void Constructor_WithLargeCapacity_ShouldAllocateSegments()
    {
        var dict = new NonBlockingDictionary<int, int>(1, 10_000);

        int capacity = GetTableCapacity(dict);
        int[] segmentLengths = GetTableSegmentLengths(dict);

        Assert.Equal(capacity, segmentLengths.Sum());
        Assert.True(segmentLengths.Length > 1);
        Assert.All(segmentLengths, length => Assert.InRange(length, 1, 4_096));
        Assert.All(segmentLengths[..^1], length => Assert.Equal(4_096, length));
    }

    /// <summary>
    /// 验证顺序写入一百万项后容量保持在增量目标内，不再跳到二百零九万槽位。
    /// </summary>
    [Fact]
    public void Resize_OneMillionSequentialEntries_ShouldUseIncrementalCapacity()
    {
        var dict = new NonBlockingDictionary<int, int>();

        for (int key = 0; key < 1_000_000; key++)
        {
            dict[key] = key;
        }
        _ = dict.ToArray();

        Assert.Equal(1_000_000, dict.Count);
        Assert.Equal(1_445_921, GetTableCapacity(dict));
        Assert.Equal(1_000_000, dict[999_999] + 1);
    }

    /// <summary>
    /// 同哈希键在小表达到拥挤阈值时才扩容，删除链中键后仍能查找和更新链尾。
    /// </summary>
    [Fact]
    public void Resize_SmallConstantHashCluster_ShouldGrowOnlyAtCrowdingThreshold()
    {
        var dict = new NonBlockingDictionary<int, int>(new ConstantHashComparer<int>());
        for (int key = 1; key <= 15; key++)
        {
            Assert.True(dict.TryAdd(key, key));
        }
        Assert.Equal(23, GetTableCapacity(dict));

        Assert.Equal(16, dict.GetOrAdd(16, static key => key));
        _ = dict.ToArray();
        Assert.Equal(47, GetTableCapacity(dict));
        Assert.True(dict.TryRemove(8, out int removed));
        Assert.Equal(8, removed);
        Assert.False(dict.ContainsKey(8));
        Assert.True(dict.TryUpdate(16, -16, 16));
        Assert.Equal(-16, dict.GetOrAdd(16, static key => key));
        Assert.True(dict.TryAdd(8, 8));

        Assert.Equal(16, dict.Count);
        for (int key = 1; key <= 16; key++)
        {
            Assert.Equal(key == 16 ? -16 : key, dict[key]);
        }
        Assert.Equal(47, GetTableCapacity(dict));
    }

    /// <summary>
    /// 验证固定哈希碰撞下的写入、更新和删除均可跨越多轮分段扩容。
    /// </summary>
    [Fact]
    public void Resize_WithConstantHashCollisions_ShouldPreserveOperations()
    {
        var dict = new NonBlockingDictionary<int, int>(new ConstantHashComparer<int>());

        for (int key = 0; key < 256; key++)
        {
            Assert.True(dict.TryAdd(key, key));
        }
        for (int key = 0; key < 256; key += 3)
        {
            Assert.True(dict.TryRemove(key, out int removed));
            Assert.Equal(key, removed);
        }
        for (int key = 1; key < 256; key += 3)
        {
            dict[key] = -key;
        }

        for (int key = 0; key < 256; key++)
        {
            if (key % 3 == 0)
            {
                Assert.False(dict.ContainsKey(key));
            }
            else
            {
                Assert.Equal(key % 3 == 1 ? -key : key, dict[key]);
            }
        }
    }

    /// <summary>
    /// 验证长整型专用键存储在跨段扩容后保持完整。
    /// </summary>
    [Fact]
    public void Resize_WithLongKeys_ShouldPreserveValues()
    {
        var dict = new NonBlockingDictionary<long, string>();

        for (long key = 0; key < 20_000; key++)
        {
            dict[key] = key.ToString();
        }

        Assert.Equal(20_000, dict.Count);
        for (long key = 0; key < 20_000; key++)
        {
            Assert.Equal(key.ToString(), dict[key]);
        }
    }

    /// <summary>
    /// 验证装箱结构键存储在跨段扩容后仍能正确查找和删除。
    /// </summary>
    [Fact]
    public void Resize_WithGuidKeys_ShouldPreserveValues()
    {
        var dict = new NonBlockingDictionary<Guid, int>();
        var keys = Enumerable.Range(0, 10_000)
            .Select(value => new Guid(value, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0))
            .ToArray();

        for (int index = 0; index < keys.Length; index++)
        {
            dict[keys[index]] = index;
        }
        for (int index = 0; index < keys.Length; index += 2)
        {
            Assert.True(dict.TryRemove(keys[index], out int removed));
            Assert.Equal(index, removed);
        }

        Assert.Equal(keys.Length / 2, dict.Count);
        for (int index = 1; index < keys.Length; index += 2)
        {
            Assert.Equal(index, dict[keys[index]]);
        }
    }

    /// <summary>
    /// 验证引用键和空引用值在分段扩容及快照中保持字典语义。
    /// </summary>
    [Fact]
    public void Resize_WithReferenceKeysAndNullValues_ShouldPreserveValues()
    {
        var dict = new NonBlockingDictionary<string, string?>();

        for (int key = 0; key < 10_000; key++)
        {
            dict[key.ToString()] = key % 2 == 0 ? null : key.ToString();
        }
        var snapshot = dict.ToArray();

        Assert.Equal(10_000, snapshot.Length);
        for (int key = 0; key < 10_000; key++)
        {
            Assert.True(dict.TryGetValue(key.ToString(), out string? value));
            Assert.Equal(key % 2 == 0 ? null : key.ToString(), value);
        }
    }

    /// <summary>
    /// 验证值工厂写入路径跨越多轮分段扩容时每个键仍只保留一个值。
    /// </summary>
    [Fact]
    public void GetOrAdd_DuringSegmentedGrowth_ShouldPreserveValues()
    {
        var dict = new NonBlockingDictionary<int, int>();

        for (int key = 0; key < 50_000; key++)
        {
            Assert.Equal(key * 2, dict.GetOrAdd(key, static value => value * 2));
        }

        Assert.Equal(50_000, dict.Count);
        for (int key = 0; key < 50_000; key++)
        {
            Assert.Equal(key * 2, dict.GetOrAdd(key, -1));
        }
    }

    /// <summary>
    /// 验证大量确定性随机增删改查在多轮扩容和墓碑整理后始终与标准字典一致。
    /// </summary>
    [Fact]
    public void RandomizedMixedOperations_ShouldMatchDictionary()
    {
        const int operationCount = 200_000;
        const int keyRange = 20_000;
        var random = new Random(20260731);
        var expected = new Dictionary<int, int>();
        var actual = new NonBlockingDictionary<int, int>();

        for (int operation = 0; operation < operationCount; operation++)
        {
            int key = random.Next(keyRange);
            int value = random.Next();
            switch (random.Next(5))
            {
                case 0:
                    expected[key] = value;
                    actual[key] = value;
                    break;
                case 1:
                    Assert.Equal(expected.TryAdd(key, value), actual.TryAdd(key, value));
                    break;
                case 2:
                    bool expectedRemoved = expected.Remove(key, out int expectedRemovedValue);
                    bool actualRemoved = actual.TryRemove(key, out int actualRemovedValue);
                    Assert.Equal(expectedRemoved, actualRemoved);
                    if (expectedRemoved)
                    {
                        Assert.Equal(expectedRemovedValue, actualRemovedValue);
                    }
                    break;
                case 3:
                    bool expectedFound = expected.TryGetValue(key, out int expectedValue);
                    bool actualFound = actual.TryGetValue(key, out int actualValue);
                    Assert.Equal(expectedFound, actualFound);
                    if (expectedFound)
                    {
                        Assert.Equal(expectedValue, actualValue);
                    }
                    break;
                default:
                    Assert.Equal(expected.ContainsKey(key), actual.ContainsKey(key));
                    break;
            }

            if ((operation & 4_095) == 0)
            {
                Assert.Equal(expected.Count, actual.Count);
                foreach (var pair in expected)
                {
                    Assert.True(actual.TryGetValue(pair.Key, out int actualValue));
                    Assert.Equal(pair.Value, actualValue);
                }
            }
        }

        Assert.Equal(expected.Count, actual.Count);
        foreach (var pair in expected)
        {
            Assert.True(actual.TryGetValue(pair.Key, out int actualValue));
            Assert.Equal(pair.Value, actualValue);
        }
    }

    #endregion

    #region Keys / Values

    [Fact]
    public void Keys_ShouldReturnAllKeys()
    {
        var dict = new NonBlockingDictionary<string, int>();
        dict["a"] = 1;
        dict["b"] = 2;
        var keys = dict.Keys.ToList();
        Assert.Equal(2, keys.Count);
        Assert.Contains("a", keys);
        Assert.Contains("b", keys);
    }

    [Fact]
    public void Values_ShouldReturnAllValues()
    {
        var dict = new NonBlockingDictionary<string, int>();
        dict["a"] = 1;
        dict["b"] = 2;
        var values = dict.Values.ToList();
        Assert.Equal(2, values.Count);
        Assert.Contains(1, values);
        Assert.Contains(2, values);
    }

    #endregion

    #region Clear

    [Fact]
    public void Clear_ShouldRemoveAllItems()
    {
        var dict = new NonBlockingDictionary<string, int>();
        dict["a"] = 1;
        dict["b"] = 2;
        dict.Clear();
        Assert.Empty(dict);
    }

    /// <summary>
    /// 验证跨段扩容后的清空操作发布最小新表，并允许后续重新写入。
    /// </summary>
    [Fact]
    public void Clear_AfterSegmentedGrowth_ShouldResetStorage()
    {
        var dict = new NonBlockingDictionary<int, int>();
        for (int key = 0; key < 20_000; key++)
        {
            dict[key] = key;
        }

        dict.Clear();
        dict[1] = 2;

        Assert.Single(dict);
        Assert.Equal(2, dict[1]);
        Assert.Equal(11, GetTableCapacity(dict));
    }

    #endregion

    #region Thread Safety

    [Fact]
    public async Task ConcurrentWrites_ShouldBeThreadSafe()
    {
        var dict = new NonBlockingDictionary<int, int>();
        var tasks = Enumerable.Range(0, 100)
            .Select(i => Task.Run(() => dict[i] = i))
            .ToArray();
        await Task.WhenAll(tasks);

        Assert.Equal(100, dict.Count);
        for (int i = 0; i < 100; i++)
        {
            Assert.Equal(i, dict[i]);
        }
    }

    [Fact]
    public async Task ConcurrentReadWrite_ShouldBeThreadSafe()
    {
        var dict = new NonBlockingDictionary<int, int>();
        dict[0] = 0;

        var writers = Enumerable.Range(0, 50)
            .Select(i => Task.Run(() => dict[i] = i))
            .ToList();
        var readers = Enumerable.Range(0, 50)
            .Select(_ => Task.Run(() => dict.TryGetValue(0, out _)))
            .ToList();

        var allTasks = new List<Task>();
        allTasks.AddRange(writers);
        allTasks.AddRange(readers);

        await Task.WhenAll(allTasks);
    }

    /// <summary>
    /// 验证多个写入线程跨越多轮分段扩容时不会丢失键值或重复计数。
    /// </summary>
    [Fact]
    public async Task ConcurrentSegmentedGrowth_ShouldPreserveAllValues()
    {
        const int workerCount = 8;
        const int itemsPerWorker = 25_000;
        var dict = new NonBlockingDictionary<int, int>();
        var tasks = Enumerable.Range(0, workerCount)
            .Select(worker => Task.Run(() =>
            {
                int start = worker * itemsPerWorker;
                int end = start + itemsPerWorker;
                for (int key = start; key < end; key++)
                {
                    dict[key] = key;
                }
            }))
            .ToArray();

        await Task.WhenAll(tasks);

        Assert.Equal(workerCount * itemsPerWorker, dict.Count);
        for (int key = 0; key < workerCount * itemsPerWorker; key++)
        {
            Assert.Equal(key, dict[key]);
        }
    }

    /// <summary>
    /// 验证多个线程在所有键共享哈希值时仍能跨扩容保存每个键值并维持准确计数。
    /// </summary>
    [Fact]
    public async Task ConcurrentConstantHashGrowth_ShouldPreserveAllValues()
    {
        const int workerCount = 4;
        const int itemsPerWorker = 64;
        var dict = new NonBlockingDictionary<int, int>(new ConstantHashComparer<int>());
        var tasks = Enumerable.Range(0, workerCount)
            .Select(worker => Task.Run(() =>
            {
                int start = worker * itemsPerWorker;
                int end = start + itemsPerWorker;
                for (int key = start; key < end; key++)
                {
                    dict[key] = key;
                }
            }))
            .ToArray();

        await Task.WhenAll(tasks);

        Assert.Equal(workerCount * itemsPerWorker, dict.Count);
        for (int key = 0; key < workerCount * itemsPerWorker; key++)
        {
            Assert.Equal(key, dict[key]);
        }
    }

    /// <summary>
    /// 验证扩容后的表在并发删除和更新时保持准确计数及最终值。
    /// </summary>
    [Fact]
    public async Task ConcurrentRemoveAndUpdate_AfterSegmentedGrowth_ShouldRemainConsistent()
    {
        const int itemCount = 120_000;
        const int workerCount = 8;
        var dict = new NonBlockingDictionary<int, int>();
        for (int key = 0; key < itemCount; key++)
        {
            dict[key] = key;
        }

        var tasks = Enumerable.Range(0, workerCount)
            .Select(worker => Task.Run(() =>
            {
                for (int key = worker; key < itemCount; key += workerCount)
                {
                    if ((key & 1) == 0)
                    {
                        Assert.True(dict.TryRemove(key, out int removed));
                        Assert.Equal(key, removed);
                    }
                    else
                    {
                        dict[key] = -key;
                    }
                }
            }))
            .ToArray();

        await Task.WhenAll(tasks);

        Assert.Equal(itemCount / 2, dict.Count);
        for (int key = 0; key < itemCount; key++)
        {
            if ((key & 1) == 0)
            {
                Assert.False(dict.ContainsKey(key));
            }
            else
            {
                Assert.Equal(-key, dict[key]);
            }
        }
    }

    /// <summary>
    /// 验证写入线程持续扩容时生成的每个快照均无重复键，最终快照包含全部数据。
    /// </summary>
    [Fact]
    public async Task Snapshot_DuringSegmentedGrowth_ShouldRemainConsistent()
    {
        const int itemCount = 200_000;
        var dict = new NonBlockingDictionary<int, int>();
        var writer = Task.Run(
            () =>
            {
                for (int key = 0; key < itemCount; key++)
                {
                    dict[key] = key;
                }
            },
            TestContext.Current.CancellationToken);

        for (int attempt = 0; attempt < 12; attempt++)
        {
            var snapshot = dict.ToArray();
            Assert.Equal(snapshot.Length, snapshot.Select(pair => pair.Key).Distinct().Count());
            await Task.Yield();
        }

        await writer;
        var finalSnapshot = dict.ToArray();

        Assert.Equal(itemCount, finalSnapshot.Length);
        Assert.Equal(itemCount, finalSnapshot.Select(pair => pair.Key).Distinct().Count());
    }

    #endregion

    #region Test Helpers

    /// <summary>预热全部公开读入口后测量相同负载，仅容许每轮快照的固定枚举器分配。</summary>
    private static void AssertValueReadsAllocateOnlyEnumerators<TValue>(TValue expected)
    {
        const int count = 1024;
        var dict = new NonBlockingDictionary<long, TValue>();
        for (var key = 0; key < count; key++) dict[key] = expected;
        var sink = expected;
        for (var key = 0; key < count; key++)
        {
            dict.TryGetValue(key, out sink);
            sink = dict[key];
            sink = dict.GetOrAdd(key, expected);
            sink = dict.GetOrAdd(key, static (_, value) => value, expected);
            sink = dict.GetOrAdd(key, static _ => throw new InvalidOperationException());
        }
        foreach (var pair in dict) sink = pair.Value;

        var hits = 0;
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var key = 0; key < count; key++)
        {
            if (dict.TryGetValue(key, out sink)) hits++;
            sink = dict[key];
            sink = dict.GetOrAdd(key, expected);
            sink = dict.GetOrAdd(key, static (_, value) => value, expected);
            sink = dict.GetOrAdd(key, static _ => throw new InvalidOperationException());
        }
        foreach (var pair in dict) sink = pair.Value;
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(count, hits);
        Assert.Equal(expected, sink);
        Assert.InRange(allocated, 0, 4096);
    }

    /// <summary>
    /// 读取当前实现表的逻辑槽位数，用于约束容量策略而不扩大生产 API。
    /// </summary>
    private static int GetTableCapacity<TKey, TValue>(NonBlockingDictionary<TKey, TValue> dictionary) where TKey : notnull
    {
        return dictionary.TableCapacity;
    }

    /// <summary>
    /// 读取当前实现表的各槽位段长度，用于验证分段分配边界。
    /// </summary>
    private static int[] GetTableSegmentLengths<TKey, TValue>(NonBlockingDictionary<TKey, TValue> dictionary) where TKey : notnull
    {
        return dictionary.TableSegmentLengths;
    }

    #endregion
}
