using System.Collections.Concurrent;
using System.Reflection;
using Xunit;

namespace TUtility.Test.CommonTest;

public class NonBlockingDictionaryTests
{
    /// <summary>
    /// 覆盖 64 槽位表中互不冲突的起始位置，使容量测试不受探测链扩容干扰。
    /// </summary>
    private static readonly int[] DistinctBucketKeys =
    [
        1, 2, 3, 4, 5, 6, 7, 15, 23, 31, 39, 47, 55, 63, 71, 79,
        87, 95, 103, 111, 119, 127, 128, 129, 130, 131, 132, 133, 134, 135, 143, 151,
        159, 167, 175, 183, 191, 199, 207, 256, 257, 258, 259, 260, 261, 262, 263, 270,
    ];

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

        Assert.Equal(64, GetTableCapacity(dict));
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

        foreach (var key in DistinctBucketKeys[..47])
        {
            Assert.True(dict.TryAdd(key, key));
        }

        foreach (var key in DistinctBucketKeys[7..47])
        {
            Assert.True(dict.TryRemove(key, out _));
        }

        Assert.True(dict.TryAdd(DistinctBucketKeys[47], DistinctBucketKeys[47]));
        _ = dict.ToArray();

        Assert.Equal(64, GetTableCapacity(dict));
        Assert.Equal(8, dict.Count);
        foreach (var key in DistinctBucketKeys[..7])
        {
            Assert.Equal(key, dict[key]);
        }
        Assert.Equal(DistinctBucketKeys[47], dict[DistinctBucketKeys[47]]);
    }

    /// <summary>
    /// 验证存活元素达到拥挤阈值时仍扩充表容量，保证后续写入具有足够探测空间。
    /// </summary>
    [Fact]
    public void Resize_WithLiveEntriesAtThreshold_ShouldGrow()
    {
        var dict = new NonBlockingDictionary<int, int>(1, 40);

        foreach (var key in DistinctBucketKeys)
        {
            Assert.True(dict.TryAdd(key, key));
        }
        _ = dict.ToArray();

        Assert.Equal(128, GetTableCapacity(dict));
        Assert.Equal(DistinctBucketKeys.Length, dict.Count);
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
    /// 读取当前实现表的槽位数，用于约束容量策略而不扩大生产 API。
    /// </summary>
    private static int GetTableCapacity<TKey, TValue>(NonBlockingDictionary<TKey, TValue> dictionary) where TKey : notnull
    {
        var tableField = dictionary.GetType().GetField("_table", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var table = tableField.GetValue(dictionary)!;

        for (var type = table.GetType(); type is not null; type = type.BaseType)
        {
            var entriesField = type.GetField("_entries", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (entriesField is not null)
            {
                return ((Array)entriesField.GetValue(table)!).Length;
            }
        }

        throw new InvalidOperationException("未找到字典槽位数组。");
    }

    #endregion
}
