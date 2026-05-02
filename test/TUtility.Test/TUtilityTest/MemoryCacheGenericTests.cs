using Xunit;

namespace TUtility.Test.CommonTest;

public class MemoryCacheGenericTests : IDisposable
{
    private readonly MemoryCache<string, int> _cache;

    public MemoryCacheGenericTests()
    {
        _cache = new MemoryCache<string, int>();
    }

    public void Dispose()
    {
        _cache.Dispose();
    }

    #region 基本操作

    [Fact]
    public void Set_And_Get_ShouldWork()
    {
        _cache.Set("key1", 42);
        Assert.Equal(42, _cache.Get("key1"));
    }

    [Fact]
    public void Get_NonExistentKey_ShouldReturnDefault()
    {
        Assert.Equal(0, _cache.Get("nonexistent"));
    }

    [Fact]
    public void ContainsKey_ExistingKey_ShouldReturnTrue()
    {
        _cache.Set("key1", 1);
        Assert.True(_cache.ContainsKey("key1"));
    }

    [Fact]
    public void ContainsKey_NonExistentKey_ShouldReturnFalse()
    {
        Assert.False(_cache.ContainsKey("nonexistent"));
    }

    [Fact]
    public void Remove_ExistingKey_ShouldRemove()
    {
        _cache.Set("key1", 1);
        var result = _cache.Remove("key1");
        Assert.Equal(1, result);
        Assert.False(_cache.ContainsKey("key1"));
    }

    [Fact]
    public void Remove_NonExistentKey_ShouldReturnZero()
    {
        var result = _cache.Remove("nonexistent");
        Assert.Equal(0, result);
    }

    [Fact]
    public void Remove_MultipleKeys_ShouldRemoveAll()
    {
        _cache.Set("key1", 1);
        _cache.Set("key2", 2);
        _cache.Set("key3", 3);

        var result = _cache.Remove("key1", "key2");
        Assert.Equal(2, result);
        Assert.False(_cache.ContainsKey("key1"));
        Assert.False(_cache.ContainsKey("key2"));
        Assert.True(_cache.ContainsKey("key3"));
    }

    [Fact]
    public void Clear_ShouldRemoveAll()
    {
        _cache.Set("key1", 1);
        _cache.Set("key2", 2);

        _cache.Clear();

        Assert.Equal(0, _cache.Count);
    }

    #endregion

    #region Count

    [Fact]
    public void Count_ShouldReturnCorrectValue()
    {
        Assert.Equal(0, _cache.Count);

        _cache.Set("key1", 1);
        Assert.Equal(1, _cache.Count);

        _cache.Set("key2", 2);
        Assert.Equal(2, _cache.Count);

        _cache.Remove("key1");
        Assert.Equal(1, _cache.Count);
    }

    #endregion

    #region 过期时间

    [Fact]
    public void Set_WithExpire_ShouldExpire()
    {
        using var cache = new MemoryCache<string, int>();
        cache.Set("key1", 42, 1);

        Assert.True(cache.ContainsKey("key1"));

        Thread.Sleep(1500);

        Assert.False(cache.ContainsKey("key1"));
    }

    [Fact]
    public void SetExpire_ShouldUpdateExpireTime()
    {
        _cache.Set("key1", 42);
        _cache.SetExpire("key1", TimeSpan.FromSeconds(1));

        Thread.Sleep(1500);

        Assert.False(_cache.ContainsKey("key1"));
    }

    [Fact]
    public void GetExpire_ShouldReturnCorrectTime()
    {
        _cache.Set("key1", 42, 60);
        var expire = _cache.GetExpire("key1");

        Assert.True(expire.TotalSeconds > 59 && expire.TotalSeconds <= 60);
    }

    [Fact]
    public void GetExpire_NonExistentKey_ShouldReturnZero()
    {
        var expire = _cache.GetExpire("nonexistent");
        Assert.Equal(TimeSpan.Zero, expire);
    }

    #endregion

    #region Add

    [Fact]
    public void Add_NewKey_ShouldAdd()
    {
        var result = _cache.Add("key1", 42);
        Assert.True(result);
        Assert.Equal(42, _cache.Get("key1"));
    }

    [Fact]
    public void Add_ExistingKey_ShouldReturnFalse()
    {
        _cache.Add("key1", 42);
        var result = _cache.Add("key1", 100);
        Assert.False(result);
        Assert.Equal(42, _cache.Get("key1"));
    }

    [Fact]
    public void Add_ExpiredKey_ShouldUpdate()
    {
        using var cache = new MemoryCache<string, int>();
        cache.Add("key1", 42, 1);

        Thread.Sleep(1500);

        var result = cache.Add("key1", 100);
        Assert.True(result);
        Assert.Equal(100, cache.Get("key1"));
    }

    #endregion

    #region Replace

    [Fact]
    public void Replace_ExistingKey_ShouldReturnOldValue()
    {
        _cache.Set("key1", 42);
        var oldValue = _cache.Replace("key1", 100);

        Assert.Equal(42, oldValue);
        Assert.Equal(100, _cache.Get("key1"));
    }

    [Fact]
    public void Replace_NonExistentKey_ShouldAddAndReturnDefault()
    {
        var oldValue = _cache.Replace("key1", 42);

        Assert.Equal(0, oldValue);
        Assert.Equal(42, _cache.Get("key1"));
    }

    #endregion

    #region TryGetValue

    [Fact]
    public void TryGetValue_ExistingKey_ShouldReturnTrue()
    {
        _cache.Set("key1", 42);
        var result = _cache.TryGetValue("key1", out var value);

        Assert.True(result);
        Assert.Equal(42, value);
    }

    [Fact]
    public void TryGetValue_NonExistentKey_ShouldReturnFalse()
    {
        var result = _cache.TryGetValue("nonexistent", out var value);

        Assert.False(result);
        Assert.Equal(0, value);
    }

    [Fact]
    public void TryGetValue_ExpiredKey_ShouldReturnFalse()
    {
        using var cache = new MemoryCache<string, int>();
        cache.Set("key1", 42, 1);

        Thread.Sleep(1500);

        var result = cache.TryGetValue("key1", out var value);
        Assert.False(result);
    }

    #endregion

    #region GetOrAdd

    [Fact]
    public void GetOrAdd_NewKey_ShouldAddAndReturn()
    {
        var value = _cache.GetOrAdd("key1", k => 42);
        Assert.Equal(42, value);
        Assert.Equal(42, _cache.Get("key1"));
    }

    [Fact]
    public void GetOrAdd_ExistingKey_ShouldReturnExisting()
    {
        _cache.Set("key1", 42);
        var value = _cache.GetOrAdd("key1", k => 100);
        Assert.Equal(42, value);
    }

    [Fact]
    public void GetOrAdd_WithExpire_ShouldSetExpire()
    {
        using var cache = new MemoryCache<string, int>();
        cache.GetOrAdd("key1", k => 42, 1);

        Thread.Sleep(1500);

        Assert.False(cache.ContainsKey("key1"));
    }

    #endregion

    #region 索引器

    [Fact]
    public void Indexer_Get_ShouldWork()
    {
        _cache.Set("key1", 42);
        Assert.Equal(42, _cache["key1"]);
    }

    [Fact]
    public void Indexer_Set_ShouldWork()
    {
        _cache["key1"] = 42;
        Assert.Equal(42, _cache.Get("key1"));
    }

    #endregion

    #region 批量操作

    [Fact]
    public void GetAll_ShouldReturnAllValues()
    {
        _cache.Set("key1", 1);
        _cache.Set("key2", 2);
        _cache.Set("key3", 3);

        var result = _cache.GetAll(new[] { "key1", "key2", "key3" });

        Assert.Equal(3, result.Count);
        Assert.Equal(1, result["key1"]);
        Assert.Equal(2, result["key2"]);
        Assert.Equal(3, result["key3"]);
    }

    [Fact]
    public void SetAll_ShouldSetAllValues()
    {
        var items = new Dictionary<string, int>
        {
            { "key1", 1 },
            { "key2", 2 },
            { "key3", 3 }
        };

        var count = _cache.SetAll(items);

        Assert.Equal(3, count);
        Assert.Equal(1, _cache.Get("key1"));
        Assert.Equal(2, _cache.Get("key2"));
        Assert.Equal(3, _cache.Get("key3"));
    }

    #endregion

    #region Keys

    [Fact]
    public void Keys_ShouldReturnAllKeys()
    {
        _cache.Set("key1", 1);
        _cache.Set("key2", 2);

        var keys = _cache.Keys;

        Assert.Contains("key1", keys);
        Assert.Contains("key2", keys);
    }

    #endregion

    #region 泛型Key测试

    [Fact]
    public void IntKey_ShouldWork()
    {
        using var cache = new MemoryCache<int, string>();
        cache.Set(1, "one");
        cache.Set(2, "two");

        Assert.Equal("one", cache.Get(1));
        Assert.Equal("two", cache.Get(2));
        Assert.True(cache.ContainsKey(1));
        Assert.False(cache.ContainsKey(3));
    }

    [Fact]
    public void GuidKey_ShouldWork()
    {
        using var cache = new MemoryCache<Guid, string>();
        var key1 = Guid.NewGuid();
        var key2 = Guid.NewGuid();

        cache.Set(key1, "value1");
        cache.Set(key2, "value2");

        Assert.Equal("value1", cache.Get(key1));
        Assert.Equal("value2", cache.Get(key2));
    }

    [Fact]
    public void CustomKey_WithComparer_ShouldWork()
    {
        using var cache = new MemoryCache<string, int>(StringComparer.OrdinalIgnoreCase);
        cache.Set("Key", 42);

        Assert.Equal(42, cache.Get("key"));
        Assert.Equal(42, cache.Get("KEY"));
        Assert.True(cache.ContainsKey("key"));
    }

    #endregion

    #region 泛型Value测试

    [Fact]
    public void ReferenceTypeValue_ShouldWork()
    {
        using var cache = new MemoryCache<string, List<int>>();
        var list = new List<int> { 1, 2, 3 };
        cache.Set("key", list);

        var result = cache.Get("key");
        Assert.NotNull(result);
        Assert.Equal(3, result.Count);
    }

    [Fact]
    public void NullableValue_ShouldWork()
    {
        using var cache = new MemoryCache<string, int?>();
        cache.Set("key1", null);
        cache.Set("key2", 42);

        Assert.Null(cache.Get("key1"));
        Assert.Equal(42, cache.Get("key2"));
    }

    [Fact]
    public void ComplexValueType_ShouldWork()
    {
        using var cache = new MemoryCache<string, DateTime>();
        var dt = DateTime.UtcNow;
        cache.Set("key", dt);

        Assert.Equal(dt, cache.Get("key"));
    }

    #endregion

    #region 并发测试

    [Fact]
    public async Task ConcurrentAccess_ShouldBeThreadSafe()
    {
        const int iterations = 1000;
        var tasks = new List<Task>();

        for (int i = 0; i < iterations; i++)
        {
            var key = $"key{i % 10}";
            var value = i;

            tasks.Add(Task.Run(() => _cache.Set(key, value)));
            tasks.Add(Task.Run(() => _cache.Get(key)));
            tasks.Add(Task.Run(() => _cache.ContainsKey(key)));
        }

        await Task.WhenAll(tasks);

        Assert.True(_cache.Count <= 10);
    }

    [Fact]
    public async Task ConcurrentReadWrite_ShouldNotCorrupt()
    {
        const int iterations = 500;
        var tasks = new List<Task>();

        for (int i = 0; i < iterations; i++)
        {
            var idx = i;
            tasks.Add(Task.Run(() =>
            {
                _cache.Set($"key{idx % 10}", idx);
                _ = _cache.Get($"key{idx % 10}");
            }, TestContext.Current.CancellationToken));
        }

        await Task.WhenAll(tasks);

        for (int i = 0; i < 10; i++)
        {
            var value = _cache.Get($"key{i}");
            Assert.True(value >= 0 && value < iterations);
        }
    }

    #endregion

    #region 容量与LRU

    [Fact]
    public void Capacity_Set_ShouldWork()
    {
        using var cache = new MemoryCache<string, int>
        {
            Capacity = 5
        };

        Assert.Equal(5, cache.Capacity);
    }

    #endregion

    #region Hash集合操作

    [Fact]
    public void HashAdd_NewKey_ShouldAdd()
    {
        _cache.HashAdd("hash1", "field1", 42);

        var value = _cache.HashGetOne("hash1", "field1");
        Assert.Equal(42, value);
    }

    [Fact]
    public void HashAdd_ExistingKey_ShouldUpdate()
    {
        _cache.HashAdd("hash1", "field1", 42);
        _cache.HashAdd("hash1", "field1", 100);

        var value = _cache.HashGetOne("hash1", "field1");
        Assert.Equal(100, value);
    }

    [Fact]
    public void HashSet_ShouldSetMultipleFields()
    {
        var dic = new Dictionary<string, int>
        {
            { "field1", 1 },
            { "field2", 2 },
            { "field3", 3 }
        };

        var result = _cache.HashSet("hash1", dic);
        Assert.True(result);

        Assert.Equal(1, _cache.HashGetOne("hash1", "field1"));
        Assert.Equal(2, _cache.HashGetOne("hash1", "field2"));
        Assert.Equal(3, _cache.HashGetOne("hash1", "field3"));
    }

    [Fact]
    public void HashDel_ShouldDeleteFields()
    {
        _cache.HashAdd("hash1", "field1", 1);
        _cache.HashAdd("hash1", "field2", 2);

        var result = _cache.HashDel("hash1", "field1");
        Assert.Equal(1, result);

        Assert.Equal(0, _cache.HashGetOne("hash1", "field1"));
        Assert.Equal(2, _cache.HashGetOne("hash1", "field2"));
    }

    [Fact]
    public void HashGet_ShouldReturnMultipleValues()
    {
        _cache.HashAdd("hash1", "field1", 1);
        _cache.HashAdd("hash1", "field2", 2);

        var values = _cache.HashGet("hash1", "field1", "field2", "field3");

        Assert.Equal(3, values.Count);
        Assert.Equal(1, values[0]);
        Assert.Equal(2, values[1]);
        Assert.Equal(0, values[2]);
    }

    [Fact]
    public void HashGetAll_ShouldReturnAllFields()
    {
        _cache.HashAdd("hash1", "field1", 1);
        _cache.HashAdd("hash1", "field2", 2);

        var all = _cache.HashGetAll("hash1");

        Assert.NotNull(all);
        Assert.Equal(2, all.Count);
        Assert.Equal(1, all["field1"]);
        Assert.Equal(2, all["field2"]);
    }

    [Fact]
    public void HashGetOne_NonExistentKey_ShouldReturnDefault()
    {
        var value = _cache.HashGetOne("nonexistent", "field1");
        Assert.Equal(0, value);
    }

    [Fact]
    public void HashGetAll_NonExistentKey_ShouldReturnNull()
    {
        var all = _cache.HashGetAll("nonexistent");
        Assert.Null(all);
    }

    [Fact]
    public void HashRemove_ShouldRemoveHash()
    {
        _cache.HashAdd("hash1", "field1", 1);
        _cache.HashAdd("hash1", "field2", 2);

        var result = _cache.HashRemove("hash1");
        Assert.Equal(1, result);

        var all = _cache.HashGetAll("hash1");
        Assert.Null(all);
    }

    #endregion

    #region 模式匹配删除

    [Fact]
    public void DelByPattern_ShouldDeleteMatchingKeys()
    {
        _cache.Set("prefix_key1", 1);
        _cache.Set("prefix_key2", 2);
        _cache.Set("other_key", 3);

        var count = _cache.DelByPattern(k => k.StartsWith("prefix_"));

        Assert.Equal(2, count);
        Assert.False(_cache.ContainsKey("prefix_key1"));
        Assert.False(_cache.ContainsKey("prefix_key2"));
        Assert.True(_cache.ContainsKey("other_key"));
    }

    #endregion

}
