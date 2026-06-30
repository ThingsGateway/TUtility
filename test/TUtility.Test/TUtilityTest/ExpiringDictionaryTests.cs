using Xunit;

namespace TUtility.Test.CommonTest;

public class ExpiringDictionaryTests : IDisposable
{
    private readonly ExpiringDictionary<string, int> _dict;

    public ExpiringDictionaryTests()
    {
        _dict = new ExpiringDictionary<string, int>(expire: 60);
    }

    public void Dispose()
    {
        _dict.Dispose();
    }

    #region TryAdd / TryGetValue

    [Fact]
    public void TryAdd_ShouldAddNewEntry()
    {
        var result = _dict.TryAdd("key", 42);
        Assert.True(result);
    }

    [Fact]
    public void TryAdd_DuplicateKey_ShouldReturnFalse()
    {
        _dict.TryAdd("key", 1);
        var result = _dict.TryAdd("key", 2);
        Assert.False(result);
    }

    [Fact]
    public void TryGetValue_ExistingKey_ShouldReturnTrueAndValue()
    {
        _dict.TryAdd("key", 42);
        var found = _dict.TryGetValue("key", out var value);
        Assert.True(found);
        Assert.Equal(42, value);
    }

    [Fact]
    public void TryGetValue_NonExistentKey_ShouldReturnFalse()
    {
        var found = _dict.TryGetValue("missing", out var value);
        Assert.False(found);
        Assert.Equal(default, value);
    }

    #endregion

    #region ContainsKey

    [Fact]
    public void ContainsKey_ExistingKey_ShouldReturnTrue()
    {
        _dict.TryAdd("key", 1);
        Assert.True(_dict.ContainsKey("key"));
    }

    [Fact]
    public void ContainsKey_NonExistentKey_ShouldReturnFalse()
    {
        Assert.False(_dict.ContainsKey("missing"));
    }

    #endregion

    #region GetOrAdd

    [Fact]
    public void GetOrAdd_NewKey_ShouldInvokeFactory()
    {
        var value = _dict.GetOrAdd("key", k => 99);
        Assert.Equal(99, value);
    }

    [Fact]
    public void GetOrAdd_ExistingKey_ShouldReturnExistingValue()
    {
        _dict.TryAdd("key", 42);
        var value = _dict.GetOrAdd("key", k => 99);
        Assert.Equal(42, value);
    }

    [Fact]
    public void GetOrAdd_NoKeyFactory_ShouldWork()
    {
        var value = _dict.GetOrAdd("key", () => 77);
        Assert.Equal(77, value);
    }

    #endregion

    #region TryRemove

    [Fact]
    public void TryRemove_ExistingKey_ShouldReturnTrue()
    {
        _dict.TryAdd("key", 1);
        var result = _dict.TryRemove("key");
        Assert.True(result);
        Assert.False(_dict.ContainsKey("key"));
    }

    [Fact]
    public void TryRemove_NonExistentKey_ShouldReturnFalse()
    {
        var result = _dict.TryRemove("missing");
        Assert.False(result);
    }

    #endregion

    #region AddOrUpdate

    [Fact]
    public void AddOrUpdate_NewKey_ShouldAddValue()
    {
        var value = _dict.AddOrUpdate("key", k => 42, (k, v) => v + 1);
        Assert.Equal(42, value);
    }

    [Fact]
    public void AddOrUpdate_ExistingKey_ShouldUpdateValue()
    {
        _dict.TryAdd("key", 42);
        var value = _dict.AddOrUpdate("key", k => 0, (k, v) => v + 10);
        Assert.Equal(52, value);
    }

    [Fact]
    public void AddOrUpdate_WithValue_NewKey_ShouldAddValue()
    {
        var value = _dict.AddOrUpdate("key", 42, (k, v) => v + 1);
        Assert.Equal(42, value);
    }

    [Fact]
    public void AddOrUpdate_WithValue_ExistingKey_ShouldUpdateValue()
    {
        _dict.TryAdd("key", 42);
        var value = _dict.AddOrUpdate("key", 0, (k, v) => v + 10);
        Assert.Equal(52, value);
    }

    [Fact]
    public void AddOrUpdate_MultipleTimes_ShouldUpdateEachTime()
    {
        _dict.TryAdd("key", 0);
        _dict.AddOrUpdate("key", 0, (k, v) => v + 1);
        _dict.AddOrUpdate("key", 0, (k, v) => v + 1);
        var value = _dict.AddOrUpdate("key", 0, (k, v) => v + 1);
        Assert.Equal(3, value);
    }

    #endregion

    #region Expiration

    [Fact]
    public void Entry_ShouldExpireAfterTimeout()
    {
        using var shortDict = new ExpiringDictionary<string, int>(expire: 1);
        shortDict.TryAdd("key", 42);

        Assert.True(shortDict.ContainsKey("key"));

        Thread.Sleep(1500);

        Assert.False(shortDict.ContainsKey("key"));
    }

    [Fact]
    public void TryAdd_AfterExpiration_ShouldSucceed()
    {
        using var shortDict = new ExpiringDictionary<string, int>(expire: 1);
        shortDict.TryAdd("key", 1);

        Thread.Sleep(1500);

        var result = shortDict.TryAdd("key", 2);
        Assert.True(result);
    }

    [Fact]
    public void TryGetValue_ExpiredEntry_ShouldReturnFalse()
    {
        using var shortDict = new ExpiringDictionary<string, int>(expire: 1);
        shortDict.TryAdd("key", 42);

        Thread.Sleep(1500);

        var found = shortDict.TryGetValue("key", out var value);
        Assert.False(found);
    }

    [Fact]
    public void GetOrAdd_ExpiredEntry_ShouldCreateNew()
    {
        using var shortDict = new ExpiringDictionary<string, int>(expire: 1);
        shortDict.TryAdd("key", 42);

        Thread.Sleep(1500);

        var value = shortDict.GetOrAdd("key", k => 99);
        Assert.Equal(99, value);
    }

    #endregion

    #region WithComparer

    [Fact]
    public void Constructor_WithComparer_ShouldRespectComparer()
    {
        using var dict = new ExpiringDictionary<string, int>(expire: 60, comparer: StringComparer.OrdinalIgnoreCase);
        dict.TryAdd("Key", 1);
        Assert.True(dict.ContainsKey("key"));
        Assert.True(dict.ContainsKey("KEY"));
    }

    [Fact]
    public void Constructor_WithComparer_GetOrAdd_ShouldWork()
    {
        using var dict = new ExpiringDictionary<string, int>(expire: 60, comparer: StringComparer.OrdinalIgnoreCase);
        dict.TryAdd("Key", 1);
        var value = dict.GetOrAdd("KEY", k => 99);
        Assert.Equal(1, value);
    }

    #endregion

    #region SafeDispose

    [Fact]
    public void Constructor_WithTryDispose_ShouldDisposeValues()
    {
        var disposed = false;
        var disposable = new DisposableTest(() => disposed = true);

        using (var dict = new ExpiringDictionary<string, DisposableTest>(expire: 60, tryDispose: true))
        {
            dict.TryAdd("key", disposable);
        }

        Assert.True(disposed);
    }

    private class DisposableTest : IDisposable
    {
        private readonly Action _onDispose;

        public DisposableTest(Action onDispose)
        {
            _onDispose = onDispose;
        }

        public void Dispose() => _onDispose();
    }

    #endregion

    #region Multiple Operations

    [Fact]
    public void MultipleEntries_ShouldWorkCorrectly()
    {
        for (int i = 0; i < 100; i++)
        {
            _dict.TryAdd($"key{i}", i);
        }

        for (int i = 0; i < 100; i++)
        {
            Assert.True(_dict.ContainsKey($"key{i}"));
            Assert.True(_dict.TryGetValue($"key{i}", out var value));
            Assert.Equal(i, value);
        }
    }

    [Fact]
    public void RemoveAndAdd_ShouldWork()
    {
        _dict.TryAdd("key", 1);
        _dict.TryRemove("key");
        var result = _dict.TryAdd("key", 2);
        Assert.True(result);
        Assert.Equal(2, _dict.GetOrAdd("key", () => 0));
    }

    #endregion
}
