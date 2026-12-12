using Xunit;

namespace TUtility.Test.CommonTest;

public class ExpiringDictionaryTests : IDisposable
{
    private readonly ExpiringDictionary<string, int> _dict;
    /// <summary>记录真实缓存热路径的分配、GC和耗时，便于同负载核对成本。</summary>
    private readonly ITestOutputHelper _output;

    /// <summary>每个用例拥有独立缓存，并使用测试输出保存成本观测。</summary>
    public ExpiringDictionaryTests(ITestOutputHelper output)
    {
        _dict = new ExpiringDictionary<string, int>(expire: 60);
        _output = output;
    }

    public void Dispose()
    {
        _dict.Dispose();
    }

    #region TryAdd / TryGetValue

    /// <summary>单条有效期覆盖字典默认值，后续更新可缩短期限；不自动过期的条目同样可再次设置有限期限。</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public async Task Set_ExplicitExpirationOverridesDefaultAndUpdatesExistingEntry(int expire)
    {
        using var cache = new ExpiringDictionary<string, long>(expire: 1);
        cache.Set("alarm", 1, expire);
        await Task.Delay(1200, TestContext.Current.CancellationToken);
        Assert.True(cache.TryGetValue("alarm", out var first));
        Assert.Equal(1, first);

        cache.Set("alarm", 2, 1);
        Assert.True(cache.TryGetValue("alarm", out var second));
        Assert.Equal(2, second);
        await Task.Delay(1200, TestContext.Current.CancellationToken);
        Assert.False(cache.TryGetValue("alarm", out _));
    }

    /// <summary>工厂命中不得为尚未需要的缺测协调分配闭包，覆盖有键和无参两个同步入口。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetOrAdd_WarmHit_ShouldNotAllocateFactoryClosures(bool parameterless)
    {
        using var cache = new ExpiringDictionary<string, string>();
        cache.Set("key", "value");
        Func<string, string?> keyed = static _ => throw new InvalidOperationException("A warm cache hit must not execute the factory.");
        Func<string?> plain = static () => throw new InvalidOperationException("A warm cache hit must not execute the factory.");
        for (var index = 0; index < 100; index++)
            _ = parameterless ? cache.GetOrAdd("key", plain) : cache.GetOrAdd("key", keyed);
        var before = GC.GetAllocatedBytesForCurrentThread();
        var length = 0;
        for (var index = 0; index < 10000; index++)
            length += (parameterless ? cache.GetOrAdd("key", plain) : cache.GetOrAdd("key", keyed)).Length;
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Equal(50000, length);
        Assert.InRange(allocated, 0, 1024);
    }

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

    /// <summary>可空值也属于有效缓存命中，读取和工厂入口不能把空值当成缺测而重复计算。</summary>
    [Fact]
    public void TryGetValue_NullableValue_ShouldRemainACacheHit()
    {
        using var dict = new ExpiringDictionary<string, string?>();
        dict.Set("key", null);
        Assert.True(dict.TryGetValue("key", out var value));
        Assert.Null(value);
        var factoryCalled = false;
        Assert.Null(dict.GetOrAdd("key", () => { factoryCalled = true; return "replacement"; }));
        Assert.False(factoryCalled);
    }

    #endregion

    /// <summary>清空时命中值和空值缓存一并失效，后续查询仍可使用原键比较器重新填充。</summary>
    [Fact]
    public void Clear_ShouldInvalidateValuesAndCachedMissesWithoutDisablingReuse()
    {
        using var dict = new ExpiringDictionary<string, string?>(comparer: StringComparer.OrdinalIgnoreCase);
        Assert.Equal("cached", dict.GetOrAdd("hit", static _ => "cached"));
        Assert.Null(dict.GetOrAdd("miss", static _ => (string?)null));

        dict.Clear();

        Assert.False(dict.TryGetValue("HIT", out _));
        Assert.False(dict.TryGetValue("MISS", out _));
        Assert.Equal("reloaded", dict.GetOrAdd("HIT", static _ => "reloaded"));
        Assert.Equal("found", dict.GetOrAdd("MISS", static _ => "found"));
        Assert.Equal("reloaded", dict.GetOrAdd("hit", static _ => "unexpected"));
        Assert.Equal("found", dict.GetOrAdd("miss", static _ => "unexpected"));
    }

    /// <summary>清空按配置释放已移除的值且不会重复释放，字典继续使用后仍能正常退场。</summary>
    [Fact]
    public void Clear_ShouldDisposeRemovedValuesOnceAndAllowFurtherUse()
    {
        var disposed = 0;
        using var dict = new ExpiringDictionary<string, DisposableTest>(tryDispose: true);
        dict.TryAdd("key", new DisposableTest(() => disposed++));

        dict.Clear();
        dict.Clear();
        Assert.Equal(1, disposed);

        dict.TryAdd("key", new DisposableTest(() => disposed++));
        Assert.True(dict.ContainsKey("key"));
        dict.Dispose();
        Assert.Equal(2, disposed);
    }

    /// <summary>替换有效项会重新计时，普通读取不会延长替换后条目的有效期。</summary>
    [Fact]
    public async Task Set_ShouldReplaceLiveValueAndRestartAbsoluteExpiration()
    {
        using var dict = new ExpiringDictionary<string, int>(expire: 2);
        dict.Set("key", 1);
        await Task.Delay(1100, TestContext.Current.CancellationToken);
        dict.Set("key", 2);
        await Task.Delay(1100, TestContext.Current.CancellationToken);
        Assert.True(dict.TryGetValue("key", out var value));
        Assert.Equal(2, value);
        await Task.Delay(1100, TestContext.Current.CancellationToken);
        Assert.False(dict.TryGetValue("key", out _));
    }

    /// <summary>重复写入同一实例不触发释放，替换与缓存退场分别释放各自拥有的值一次。</summary>
    [Fact]
    public void Set_ShouldDisposeReplacedValuesWithoutDisposingRetainedInstance()
    {
        var firstDisposed = 0;
        var secondDisposed = 0;
        using var dict = new ExpiringDictionary<string, DisposableTest>(tryDispose: true);
        var first = new DisposableTest(() => firstDisposed++);
        var second = new DisposableTest(() => secondDisposed++);
        dict.Set("key", first);
        dict.Set("key", first);
        Assert.Equal(0, firstDisposed);
        dict.Set("key", second);
        Assert.Equal(1, firstDisposed);
        Assert.Equal(0, secondDisposed);
        dict.Dispose();
        dict.Dispose();
        Assert.Equal(1, firstDisposed);
        Assert.Equal(1, secondDisposed);
    }

    /// <summary>值类型热更新复用已有缓存项，未启用释放时不能因默认旧值装箱产生逐次分配。</summary>
    [Fact]
    public void Set_ShouldAvoidAllocationsWhenUpdatingValueTypes()
    {
        using var dict = new ExpiringDictionary<string, int>();
        for (var index = 0; index < 1000; index++) dict.Set("key", index);
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 10000; index++) dict.Set("key", index);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.InRange(allocated, 0, 1024);
        Assert.True(dict.TryGetValue("key", out var value));
        Assert.Equal(9999, value);
    }

    /// <summary>报警使用的二元键与单条有效期复用已有条目，十万次读写保持值正确且没有逐次托管分配。</summary>
    [Fact]
    public void Set_ExplicitExpirationTupleKeyReportsAllocationAndCollections()
    {
        using var cache = new ExpiringDictionary<(string DeviceName, string VariableName), long>();
        var key = (DeviceName: "a_b", VariableName: "c");
        for (var index = 0; index < 1000; index++) cache.Set(key, index, 2147484);
        var gen0 = GC.CollectionCount(0);
        var gen1 = GC.CollectionCount(1);
        var gen2 = GC.CollectionCount(2);
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var before = GC.GetAllocatedBytesForCurrentThread();
        long sum = 0;
        const int iterations = 100000;
        for (var index = 0; index < iterations; index++)
        {
            cache.Set(key, index, 2147484);
            Assert.True(cache.TryGetValue(key, out var value));
            sum += value;
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(started);

        Assert.Equal(4999950000, sum);
        Assert.InRange(allocated, 0, 1024);
        _output.WriteLine($"iterations={iterations}, allocatedBytes={allocated}, gen0={GC.CollectionCount(0) - gen0}, gen1={GC.CollectionCount(1) - gen1}, gen2={GC.CollectionCount(2) - gen2}, elapsedMs={elapsed.TotalMilliseconds:F3}");
    }

    /// <summary>替换值的释放允许另一线程重新写入字典，防止用户释放逻辑与字典写入锁互相等待。</summary>
    [Fact]
    public async Task Set_WhenDisposingOldValue_ShouldNotHoldGate()
    {
        using var dict = new ExpiringDictionary<string, object>(tryDispose: true);
        Task? writer = null;
        var completedDuringDispose = false;
        var previous = new DisposableTest(() =>
        {
            writer = Task.Run(() => dict.TryAdd("from-dispose", new object()));
            completedDuringDispose = writer.Wait(TimeSpan.FromSeconds(2));
        });
        dict.Set("key", previous);
        await Task.Run(() => dict.Set("key", new object()), TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        if (writer != null) await writer.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
        Assert.True(completedDuringDispose);
        Assert.True(dict.ContainsKey("from-dispose"));
    }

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

    /// <summary>失效撤销旧工厂的发布资格，新一代计算不等待旧结果且不被其覆盖。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Invalidation_ShouldDetachPendingFactory(bool removeKey)
    {
        using var dict = new ExpiringDictionary<string, string>();
        var pending = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var oldRead = dict.GetOrAdd("key", () => pending.Task);
        if (removeKey) Assert.False(dict.TryRemove("key"));
        else dict.Clear();
        var newRead = dict.GetOrAdd("key", () => Task.FromResult<string?>("new"));
        Assert.Equal("new", await newRead.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        pending.SetResult("old");
        Assert.Equal("old", await oldRead);
        Assert.True(dict.TryGetValue("key", out var cached));
        Assert.Equal("new", cached);
    }

    /// <summary>释放后的迟到结果由原调用者持有，缓存不能重新接纳或提前释放它。</summary>
    [Fact]
    public async Task Dispose_ShouldLeaveUnpublishedFactoryResultToCaller()
    {
        using var dict = new ExpiringDictionary<string, MemoryStream>(tryDispose: true);
        using var result = new MemoryStream();
        var pending = new TaskCompletionSource<MemoryStream?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var read = dict.GetOrAdd("key", () => pending.Task);
        dict.Dispose();
        pending.SetResult(result);
        Assert.Same(result, await read);
        Assert.True(result.CanRead);
        Assert.False(dict.ContainsKey("key"));
        Assert.Throws<ObjectDisposedException>(() => dict.Set("key", result));
    }

    /// <summary>多个等待者只完成一次发布及淘汰处理，不能重复释放同一个工厂结果。</summary>
    [Fact]
    public async Task PendingWaiters_ShouldDisposeRejectedValueOnce()
    {
        using var dict = new ExpiringDictionary<string, DisposableTest>(tryDispose: true);
        var disposed = 0;
        var pending = new TaskCompletionSource<DisposableTest?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var reads = Enumerable.Range(0, 12).Select(_ => dict.GetOrAdd("key", () => pending.Task)).ToArray();
        var winner = new DisposableTest(() => { });
        dict.Set("key", winner);
        pending.SetResult(new DisposableTest(() => Interlocked.Increment(ref disposed)));
        var values = await Task.WhenAll(reads);
        Assert.All(values, value => Assert.Same(winner, value));
        Assert.Equal(1, disposed);
    }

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

    [Fact]
    public void TryRemove_WhenTryDisposeFalse_ShouldNotDisposeValue()
    {
        var disposed = false;
        var disposable = new DisposableTest(() => disposed = true);

        using var dict = new ExpiringDictionary<string, DisposableTest>(expire: 60, tryDispose: false);
        dict.TryAdd("key", disposable);
        dict.TryRemove("key");

        Assert.False(disposed);
    }

    [Fact]
    public void TryRemove_WhenTryDisposeTrue_ShouldDisposeValue()
    {
        var disposed = false;
        var disposable = new DisposableTest(() => disposed = true);

        using var dict = new ExpiringDictionary<string, DisposableTest>(expire: 60, tryDispose: true);
        dict.TryAdd("key", disposable);
        dict.TryRemove("key");

        Assert.True(disposed);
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

    [Fact]
    public void AddOrUpdate_Concurrent_ShouldUpdateAtomically()
    {
        using var dict = new ExpiringDictionary<string, int>(expire: 60);

        Parallel.For(0, 200, _ => dict.AddOrUpdate("key", 1, (_, value) => value + 1));

        Assert.True(dict.TryGetValue("key", out var value));
        Assert.Equal(200, value);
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

    /// <summary>过期项按缺测返回默认值，调用方无法通过输出参数继续取得已失效的数据。</summary>
    [Fact]
    public void TryGetValue_ExpiredEntry_ShouldReturnFalse()
    {
        using var shortDict = new ExpiringDictionary<string, int>(expire: 1);
        shortDict.TryAdd("key", 42);

        Thread.Sleep(1500);

        var found = shortDict.TryGetValue("key", out var value);
        Assert.False(found);
        Assert.Equal(0, value);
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

    [Fact]
    public async Task AddOrUpdate_WhenDisposingOldValue_ShouldNotHoldGate()
    {
        using var dict = new ExpiringDictionary<string, object>(expire: 60, tryDispose: true);
        var disposable = new DisposableTest(() => dict.TryAdd("from-dispose", new object()));
        dict.TryAdd("key", disposable);

        var task = Task.Run(() => dict.AddOrUpdate("key", new object(), (_, _) => new object()), TestContext.Current.CancellationToken);
        await task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

        Assert.True(dict.ContainsKey("from-dispose"));
    }

    [Fact]
    public async Task AddOrUpdate_ReentrantFactory_ShouldNotDeadlock()
    {
        using var dict = new ExpiringDictionary<string, int>(expire: 60);
        dict.TryAdd("key", 1);

        var task = Task.Run(() => dict.AddOrUpdate("key", 0, (_, value) =>
        {
            dict.TryAdd("other", 2);
            return value + 1;
        }), TestContext.Current.CancellationToken);
        var result = await task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

        Assert.Equal(2, result);
        Assert.True(dict.ContainsKey("other"));
    }

    [Fact]
    public void GetOrAdd_Concurrent_ShouldCallFactoryOnce()
    {
        using var dict = new ExpiringDictionary<string, string>(expire: 60);
        var calls = 0;

        Parallel.For(0, 20, _ =>
        {
            var value = dict.GetOrAdd("key", _ =>
            {
                Interlocked.Increment(ref calls);
                Thread.Sleep(20);
                return "value";
            });

            Assert.Equal("value", value);
        });

        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task GetOrAdd_AsyncConcurrent_ShouldCallFactoryOnce()
    {
        using var dict = new ExpiringDictionary<string, string>(expire: 60);
        var calls = 0;

        var tasks = Enumerable.Range(0, 20).Select(_ => dict.GetOrAdd("key", async _ =>
        {
            Interlocked.Increment(ref calls);
            await Task.Delay(20, TestContext.Current.CancellationToken);
            return "value";
        }));

        var values = await Task.WhenAll(tasks);

        Assert.All(values, value => Assert.Equal("value", value));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task GetOrAdd_ReentrantDifferentKey_ShouldNotDeadlock()
    {
        using var dict = new ExpiringDictionary<Type, string>(expire: 60);

        var task = Task.Run(() => dict.GetOrAdd(typeof(string), _ =>
            dict.GetOrAdd(typeof(object), _ => "base") + "-child"), TestContext.Current.CancellationToken);

        var value = await task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);

        Assert.Equal("base-child", value);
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
