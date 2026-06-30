using Xunit;

namespace TUtility.Test.CommonTest;

public class MemoryCacheTests : IDisposable
{
    private readonly MemoryCache _cache;

    public MemoryCacheTests()
    {
        _cache = new MemoryCache();
    }

    public void Dispose()
    {
        _cache.Dispose();
    }

    #region Set / Get

    [Fact]
    public void Set_ShouldStoreValue()
    {
        _cache.Set("key1", 42);
        var result = _cache.Get<int>("key1");
        Assert.Equal(42, result);
    }

    [Fact]
    public void Set_StringValue_ShouldStoreAndRetrieve()
    {
        _cache.Set("name", "Hello");
        var result = _cache.Get<string>("name");
        Assert.Equal("Hello", result);
    }

    [Fact]
    public void Set_OverwriteExisting_ShouldUpdate()
    {
        _cache.Set("key", 1);
        _cache.Set("key", 2);
        Assert.Equal(2, _cache.Get<int>("key"));
    }

    [Fact]
    public void Set_WithTimeSpanExpiry_ShouldStoreValue()
    {
        _cache.Set("key", 42, TimeSpan.FromSeconds(60));
        var result = _cache.Get<int>("key");
        Assert.Equal(42, result);
    }

    [Fact]
    public void Get_NonExistentKey_ShouldReturnDefault()
    {
        var result = _cache.Get<int>("nonexistent");
        Assert.Equal(default, result);
    }

    [Fact]
    public void Get_NonExistentKey_ReferenceType_ShouldReturnNull()
    {
        var result = _cache.Get<string>("nonexistent");
        Assert.Null(result);
    }

    #endregion

    #region ContainsKey

    [Fact]
    public void ContainsKey_ExistingKey_ShouldReturnTrue()
    {
        _cache.Set("key", 1);
        Assert.True(_cache.ContainsKey("key"));
    }

    [Fact]
    public void ContainsKey_NonExistentKey_ShouldReturnFalse()
    {
        Assert.False(_cache.ContainsKey("missing"));
    }

    [Fact]
    public void ContainsKey_ExpiredKey_ShouldReturnFalse()
    {
        _cache.Set("key", 1, 1);
        Thread.Sleep(1500);
        Assert.False(_cache.ContainsKey("key"));
    }

    #endregion

    #region Remove

    [Fact]
    public void Remove_SingleKey_ShouldRemoveEntry()
    {
        _cache.Set("key", 1);
        var removed = _cache.Remove("key");
        Assert.Equal(1, removed);
        Assert.False(_cache.ContainsKey("key"));
    }

    [Fact]
    public void Remove_NonExistentKey_ShouldReturnZero()
    {
        var removed = _cache.Remove("missing");
        Assert.Equal(0, removed);
    }

    [Fact]
    public void Remove_MultipleKeys_ShouldRemoveAll()
    {
        _cache.Set("a", 1);
        _cache.Set("b", 2);
        _cache.Set("c", 3);
        var removed = _cache.Remove("a", "b", "nonexistent");
        Assert.Equal(2, removed);
        Assert.False(_cache.ContainsKey("a"));
        Assert.False(_cache.ContainsKey("b"));
        Assert.True(_cache.ContainsKey("c"));
    }

    #endregion

    #region Clear

    [Fact]
    public void Clear_ShouldRemoveAllEntries()
    {
        _cache.Set("a", 1);
        _cache.Set("b", 2);
        _cache.Clear();
        Assert.Equal(0, _cache.Count);
        Assert.False(_cache.ContainsKey("a"));
    }

    #endregion

    #region Count / Keys

    [Fact]
    public void Count_ShouldReflectEntries()
    {
        Assert.Equal(0, _cache.Count);
        _cache.Set("a", 1);
        Assert.Equal(1, _cache.Count);
        _cache.Set("b", 2);
        Assert.Equal(2, _cache.Count);
    }

    [Fact]
    public void Keys_ShouldReturnAllKeys()
    {
        _cache.Set("x", 1);
        _cache.Set("y", 2);
        var keys = _cache.Keys;
        Assert.Contains("x", keys);
        Assert.Contains("y", keys);
    }

    #endregion

    #region Expiration

    [Fact]
    public void Set_WithExpiry_ShouldExpireAfterTimeout()
    {
        _cache.Set("expire", "value", 1);
        Assert.Equal("value", _cache.Get<string>("expire"));

        Thread.Sleep(1500);

        Assert.Null(_cache.Get<string>("expire"));
    }

    [Fact]
    public void SetExpire_ShouldUpdateExpiry()
    {
        _cache.Set("key", "val", 100);
        var result = _cache.SetExpire("key", TimeSpan.FromSeconds(1));
        Assert.True(result);
    }

    [Fact]
    public void SetExpire_NonExistentKey_ShouldReturnFalse()
    {
        var result = _cache.SetExpire("missing", TimeSpan.FromSeconds(10));
        Assert.False(result);
    }

    [Fact]
    public void GetExpire_ShouldReturnRemainingTime()
    {
        _cache.Set("key", "val", 100);
        var expire = _cache.GetExpire("key");
        Assert.True(expire > TimeSpan.Zero);
    }

    [Fact]
    public void GetExpire_NonExistentKey_ShouldReturnZero()
    {
        var expire = _cache.GetExpire("missing");
        Assert.Equal(TimeSpan.Zero, expire);
    }

    #endregion

    #region Add

    [Fact]
    public void Add_NewKey_ShouldSucceed()
    {
        var result = _cache.Add("newKey", 42);
        Assert.True(result);
        Assert.Equal(42, _cache.Get<int>("newKey"));
    }

    [Fact]
    public void Add_ExistingKey_ShouldReturnFalse()
    {
        _cache.Set("existingKey", 1);
        var result = _cache.Add("existingKey", 2);
        Assert.False(result);
        Assert.Equal(1, _cache.Get<int>("existingKey"));
    }

    [Fact]
    public void Add_ExpiredKey_ShouldUpdate()
    {
        _cache.Set("expiringKey", 1, 1);
        Thread.Sleep(1500);
        var result = _cache.Add("expiringKey", 2);
        Assert.True(result);
    }

    [Fact]
    public void Add_WithExpiry_ShouldExpire()
    {
        _cache.Add("expireKey", "value", 1);
        Assert.Equal("value", _cache.Get<string>("expireKey"));
        Thread.Sleep(1500);
        Assert.Null(_cache.Get<string>("expireKey"));
    }

    #endregion

    #region Replace

    [Fact]
    public void Replace_ExistingKey_ShouldReturnOldValue()
    {
        _cache.Set("key", 1);
        var oldValue = _cache.Replace("key", 2);
        Assert.Equal(1, oldValue);
        Assert.Equal(2, _cache.Get<int>("key"));
    }

    [Fact]
    public void Replace_NonExistentKey_ShouldReturnDefault()
    {
        var oldValue = _cache.Replace("nonexistent", 1);
        Assert.Equal(default, oldValue);
        Assert.Equal(1, _cache.Get<int>("nonexistent"));
    }

    [Fact]
    public void Replace_ExpiredKey_ShouldReturnDefault()
    {
        _cache.Set("expiringKey", 1, 1);
        Thread.Sleep(1500);
        var oldValue = _cache.Replace("expiringKey", 2);
        Assert.Equal(default, oldValue);
    }

    #endregion

    #region TryGetValue

    [Fact]
    public void TryGetValue_ExistingKey_ShouldReturnTrue()
    {
        _cache.Set("key", 42);
        var result = _cache.TryGetValue<int>("key", out var value);
        Assert.True(result);
        Assert.Equal(42, value);
    }

    [Fact]
    public void TryGetValue_NonExistentKey_ShouldReturnFalse()
    {
        var result = _cache.TryGetValue<int>("nonexistent", out var value);
        Assert.False(result);
        Assert.Equal(default, value);
    }

    [Fact]
    public void TryGetValue_ExpiredKey_ShouldReturnFalse()
    {
        _cache.Set("key", 42, 1);
        Thread.Sleep(1500);
        var result = _cache.TryGetValue<int>("key", out var value);
        Assert.False(result);
    }

    #endregion

    #region GetOrAdd

    [Fact]
    public void GetOrAdd_ExistingKey_ShouldReturnExistingValue()
    {
        _cache.Set("key", 1);
        var result = _cache.GetOrAdd("key", k => 2);
        Assert.Equal(1, result);
    }

    [Fact]
    public void GetOrAdd_NewKey_ShouldCallFactoryAndStore()
    {
        var result = _cache.GetOrAdd("newKey", k =>
        {
            Assert.Equal("newKey", k);
            return 42;
        });
        Assert.Equal(42, result);
        Assert.Equal(42, _cache.Get<int>("newKey"));
    }

    [Fact]
    public void GetOrAdd_WithExpiry_ShouldStoreWithExpiry()
    {
        var result = _cache.GetOrAdd("expKey", k => "value", 1);
        Assert.Equal("value", result);
        Thread.Sleep(1500);
        Assert.Null(_cache.Get<string>("expKey"));
    }

    #endregion

    #region Hash Operations

    [Fact]
    public void HashAdd_NewField_ShouldAdd()
    {
        _cache.HashAdd("hashKey", "field1", 42);
        var result = _cache.HashGetOne<int>("hashKey", "field1");
        Assert.Equal(42, result);
    }

    [Fact]
    public void HashAdd_ExistingField_ShouldUpdate()
    {
        _cache.HashAdd("hashKey", "field1", 1);
        _cache.HashAdd("hashKey", "field1", 2);
        var result = _cache.HashGetOne<int>("hashKey", "field1");
        Assert.Equal(2, result);
    }

    [Fact]
    public void HashSet_MultipleFields_ShouldAddAll()
    {
        var dict = new Dictionary<string, int>
        {
            { "field1", 1 },
            { "field2", 2 }
        };
        _cache.HashSet("hashKey", dict);
        Assert.Equal(1, _cache.HashGetOne<int>("hashKey", "field1"));
        Assert.Equal(2, _cache.HashGetOne<int>("hashKey", "field2"));
    }

    [Fact]
    public void HashDel_ExistingField_ShouldRemove()
    {
        _cache.HashAdd("hashKey", "field1", 1);
        _cache.HashAdd("hashKey", "field2", 2);
        var removed = _cache.HashDel<int>("hashKey", "field1");
        Assert.Equal(1, removed);
        Assert.Equal(0, _cache.HashGetOne<int>("hashKey", "field1"));
    }

    [Fact]
    public void HashDel_NonExistentField_ShouldReturnZero()
    {
        _cache.HashAdd("hashKey", "field1", 1);
        var removed = _cache.HashDel<int>("hashKey", "nonexistent");
        Assert.Equal(0, removed);
    }

    [Fact]
    public void HashGet_MultipleFields_ShouldReturnValues()
    {
        _cache.HashAdd("hashKey", "field1", 1);
        _cache.HashAdd("hashKey", "field2", 2);
        var result = _cache.HashGet<int>("hashKey", "field1", "field2", "nonexistent");
        Assert.Equal(3, result.Count);
        Assert.Equal(1, result[0]);
        Assert.Equal(2, result[1]);
        Assert.Equal(default, result[2]);
    }

    [Fact]
    public void HashGetAll_ShouldReturnAllFields()
    {
        _cache.HashAdd("hashKey", "field1", 1);
        _cache.HashAdd("hashKey", "field2", 2);
        var result = _cache.HashGetAll<int>("hashKey");
        Assert.Equal(2, result.Count);
        Assert.Equal(1, result["field1"]);
        Assert.Equal(2, result["field2"]);
    }

    #endregion

    #region DelByPattern

    [Fact]
    public void DelByPattern_ShouldRemoveMatchingKeys()
    {
        _cache.Set("prefix_key1", 1);
        _cache.Set("prefix_key2", 2);
        _cache.Set("other_key", 3);
        var removed = _cache.DelByPattern("prefix_");
        Assert.Equal(2, removed);
        Assert.False(_cache.ContainsKey("prefix_key1"));
        Assert.False(_cache.ContainsKey("prefix_key2"));
        Assert.True(_cache.ContainsKey("other_key"));
    }

    [Fact]
    public void DelByPattern_NoMatch_ShouldReturnZero()
    {
        _cache.Set("key1", 1);
        var removed = _cache.DelByPattern("nonexistent_");
        Assert.Equal(0, removed);
    }

    #endregion

    #region Indexer

    [Fact]
    public void Indexer_Get_ShouldReturnValue()
    {
        _cache.Set("key", 42);
        Assert.Equal(42, _cache["key"]);
    }

    [Fact]
    public void Indexer_Set_ShouldStoreValue()
    {
        _cache["key"] = 42;
        Assert.Equal(42, _cache.Get<int>("key"));
    }

    #endregion

    #region Static Instance

    [Fact]
    public void Instance_ShouldNotBeNull()
    {
        Assert.NotNull(MemoryCache.Instance);
    }

    #endregion

    #region Name and Properties

    [Fact]
    public void Name_ShouldBeSet()
    {
        Assert.NotNull(_cache.Name);
        Assert.Equal("Memory", _cache.Name);
    }

    [Fact]
    public void Expire_DefaultShouldBe3600()
    {
        Assert.Equal(3600, _cache.Expire);
    }

    [Fact]
    public void Capacity_DefaultShouldBe100000()
    {
        Assert.Equal(100_000, _cache.Capacity);
    }

    [Fact]
    public void Period_DefaultShouldBe60()
    {
        Assert.Equal(60, _cache.Period);
    }

    #endregion

    #region ToString

    [Fact]
    public void ToString_ShouldReturnName()
    {
        var str = _cache.ToString();
        Assert.NotNull(str);
        Assert.NotEmpty(str);
    }

    #endregion

    #region GetAll

    [Fact]
    public void GetAll_ShouldReturnAllItems()
    {
        _cache.Set("key1", 1);
        _cache.Set("key2", 2);
        var all = _cache.GetAll();
        Assert.True(all.ContainsKey("key1"));
        Assert.True(all.ContainsKey("key2"));
    }

    #endregion
}
