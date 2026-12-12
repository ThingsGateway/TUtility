using System.Collections.Concurrent;

namespace TUtility;

/// <summary>
/// 过期字典。支持自动过期清理的字典实现
/// </summary>
/// <typeparam name="TKey">键类型。</typeparam>
/// <typeparam name="TValue">值类型。</typeparam>
[UnconditionalSuppressMessage("Trimming", "IL2091", Justification = "所有 Lazy 实例均显式提供值工厂，不使用 TValue 的无参构造函数。")]
public class ExpiringDictionary<TKey, TValue> : IDisposable where TKey : notnull
{
    private volatile NonBlockingDictionary<TKey, ExpiringCacheItem<TValue>> _dict;

    private readonly TimerX _cleanupTimer;
    private readonly object _gate = new();
    /// <summary>同步工厂首次缺测时才创建协调表，普通字典读写不承担其初始化开销。</summary>
    private ConcurrentDictionary<TKey, Lazy<TValue?>>? _syncGetOrAddValues;
    /// <summary>异步工厂首次缺测时才创建协调表，同步使用场景不保留异步协调状态。</summary>
    private ConcurrentDictionary<TKey, Lazy<Task<TValue?>>>? _asyncGetOrAddValues;
    /// <summary>终止写入和迟到工厂发布；已返回给调用者的值不由失效路径再次释放。</summary>
    private volatile bool _disposed;
    private int defaultExpire = 3600;
    private bool tryDispose;
    IEqualityComparer<TKey>? comparer;
    /// <summary>
    /// 初始化过期字典。
    /// </summary>
    /// <param name="expire">默认过期时间，秒。</param>
    /// <param name="comparer">键比较器。</param>
    /// <param name="tryDispose">是否在清理时尝试释放值。</param>
    public ExpiringDictionary(int expire = 3600, IEqualityComparer<TKey>? comparer = null, bool tryDispose = false)
    {
        defaultExpire = expire;
        this.comparer = comparer;
        _dict = new NonBlockingDictionary<TKey, ExpiringCacheItem<TValue>>(comparer);
        this.tryDispose = tryDispose;
        _cleanupTimer = new TimerX(TimerClear, null, 60000, 60000) { Async = true };
    }

    /// <summary>
    /// 尝试添加键值对。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="value">值。</param>
    /// <returns>如果添加成功，则为 true；否则为 false。</returns>
    public bool TryAdd(TKey key, TValue value)
    {
        TValue? oldValueToDispose = default;
        bool result;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_dict.TryGetValue(key, out var item))
            {
                if (!item.Expired)
                {
                    result = false;
                }
                else
                {
                    oldValueToDispose = SetItemValue(item, value);
                    result = true;
                }
            }
            else
            {
                result = _dict.TryAdd(key, new ExpiringCacheItem<TValue>(value, defaultExpire));
            }
        }

        oldValueToDispose.TryDispose();
        return result;
    }

    /// <summary>直接写入值并重置有效期，按配置在锁外释放旧值，重复写入同一实例不会释放该实例。</summary>
    /// <param name="key">缓存键。</param>
    /// <param name="value">由调用方完成构造的新值。</param>
    public void Set(TKey key, TValue value) => Set(key, value, defaultExpire);

    /// <summary>按本条记录的有效期写入值，更新和清理共用锁，旧值仍在锁外按所有权释放。</summary>
    /// <param name="key">缓存键。</param>
    /// <param name="value">由调用方完成构造的新值。</param>
    /// <param name="expire">本条记录的有效秒数；小于等于零表示不自动过期。</param>
    public void Set(TKey key, TValue value, int expire)
    {
        TValue? oldValueToDispose = default;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_dict.TryGetValue(key, out var item) && item != null)
                oldValueToDispose = SetItemValue(item, value, expire);
            else
                _dict.TryAdd(key, new ExpiringCacheItem<TValue>(value, expire));
        }

        if (tryDispose) oldValueToDispose.TryDispose();
    }

    /// <summary>
    /// 确定是否包含指定键。
    /// </summary>
    /// <param name="key">键。</param>
    /// <returns>如果包含且未过期，则为 true；否则为 false。</returns>
    public bool ContainsKey(TKey key)
    {
        if (_disposed) return false;
        if (!_dict.TryGetValue(key, out var item) || item == null) return false;
        return !item.Expired;
    }

    /// <summary>
    /// 只返回未过期的值，命中不修改条目，未命中时输出默认值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="value">获取到的值。</param>
    /// <returns>如果获取成功且未过期，则为 true；否则为 false。</returns>
    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value)
    {
        value = default!;

        if (_disposed) return false;
        if (!_dict.TryGetValue(key, out var item) || item == null || item.Expired) return false;

        value = item.Value!;
        return true;
    }

    /// <summary>
    /// 获取或添加值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="func">值工厂函数。</param>
    /// <returns>获取或添加的值。</returns>
    public TValue GetOrAdd(TKey key, Func<TKey, TValue?> func)
    {
        ArgumentNullException.ThrowIfNull(func);

        if (TryGetValue(key, out var value)) return value!;

        ConcurrentDictionary<TKey, Lazy<TValue?>> factories;
        Lazy<TValue?> state;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (TryGetValue(key, out value)) return value!;
            factories = GetSyncFactories();
            if (!factories.TryGetValue(key, out state!))
            {
                factories[key] = state = CreateSyncFactory(key, func);
            }
        }
        try
        {
            return state.Value!;
        }
        finally
        {
            factories.TryRemove(new KeyValuePair<TKey, Lazy<TValue?>>(key, state));
        }
    }
    /// <summary>
    /// 获取或添加值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="func">值工厂函数。</param>
    /// <returns>获取或添加的值。</returns>
    public async Task<TValue> GetOrAdd(TKey key, Func<TKey, Task<TValue?>> func)
    {
        ArgumentNullException.ThrowIfNull(func);

        if (TryGetValue(key, out var value)) return value!;

        ConcurrentDictionary<TKey, Lazy<Task<TValue?>>> factories;
        Lazy<Task<TValue?>> state;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (TryGetValue(key, out value)) return value!;
            factories = GetAsyncFactories();
            if (!factories.TryGetValue(key, out state!))
            {
                factories[key] = state = CreateAsyncFactory(key, func);
            }
        }
        try
        {
            return (await state.Value.ConfigureAwait(false))!;
        }
        finally
        {
            factories.TryRemove(new KeyValuePair<TKey, Lazy<Task<TValue?>>>(key, state));
        }
    }
    /// <summary>
    /// 获取或添加值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="func">值工厂函数。</param>
    /// <returns>获取或添加的值。</returns>
    public TValue GetOrAdd(TKey key, Func<TValue?> func)
    {
        ArgumentNullException.ThrowIfNull(func);

        if (TryGetValue(key, out var value)) return value!;

        return GetOrAdd(key, BindFactory(func));
    }

    /// <summary>
    /// 获取或添加值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="func">值工厂函数。</param>
    /// <returns>获取或添加的值。</returns>
    public Task<TValue> GetOrAdd(TKey key, Func<Task<TValue?>> func)
    {
        ArgumentNullException.ThrowIfNull(func);

        if (TryGetValue(key, out var value)) return Task.FromResult(value!);

        return GetOrAdd(key, BindFactory(func));
    }

    /// <summary>
    /// 尝试移除指定键。
    /// </summary>
    /// <param name="key">键。</param>
    /// <returns>如果移除成功，则为 true；否则为 false。</returns>
    public bool TryRemove(TKey key)
    {
        TValue? valueToDispose = default;
        bool result;
        lock (_gate)
        {
            _syncGetOrAddValues?.TryRemove(key, out _);
            _asyncGetOrAddValues?.TryRemove(key, out _);
            result = _dict.TryRemove(key, out var data);
            if (result && tryDispose && data != null)
                valueToDispose = data.Value;
        }

        valueToDispose.TryDispose();
        return result;
    }

    /// <summary>
    /// 添加或更新值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="addValueFactory">添加值工厂函数。</param>
    /// <param name="updateValueFactory">更新值工厂函数。</param>
    /// <returns>添加或更新后的值。</returns>
    public TValue AddOrUpdate(TKey key, Func<TKey, TValue> addValueFactory, Func<TKey, TValue, TValue> updateValueFactory)
    {
        ArgumentNullException.ThrowIfNull(addValueFactory);
        ArgumentNullException.ThrowIfNull(updateValueFactory);

        TValue? oldValueToDispose = default;
        TValue result;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_dict.TryGetValue(key, out var item) && item != null)
            {
                if (item.Expired)
                {
                    oldValueToDispose = SetItemValue(item, addValueFactory(key));
                    result = item.Visit()!;
                }
                else
                {
                    oldValueToDispose = SetItemValue(item, updateValueFactory(key, item.Visit()!));
                    result = item.Visit()!;
                }
            }
            else
            {
                item = new ExpiringCacheItem<TValue>(addValueFactory(key), defaultExpire);
                _dict.TryAdd(key, item);
                result = item.Visit()!;
            }
        }

        oldValueToDispose.TryDispose();
        return result;
    }

    /// <summary>
    /// 添加或更新值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="addValueFactory">添加值。</param>
    /// <param name="updateValueFactory">更新值工厂函数。</param>
    /// <returns>添加或更新后的值。</returns>
    public TValue AddOrUpdate(TKey key, TValue addValueFactory, Func<TKey, TValue, TValue> updateValueFactory)
    {
        ArgumentNullException.ThrowIfNull(updateValueFactory);

        TValue? oldValueToDispose = default;
        TValue result;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_dict.TryGetValue(key, out var item) && item != null)
            {
                if (item.Expired)
                {
                    oldValueToDispose = SetItemValue(item, addValueFactory);
                    result = item.Visit()!;
                }
                else
                {
                    oldValueToDispose = SetItemValue(item, updateValueFactory(key, item.Visit()!));
                    result = item.Visit()!;
                }
            }
            else
            {
                item = new ExpiringCacheItem<TValue>(addValueFactory, defaultExpire);
                _dict.TryAdd(key, item);
                result = item.Visit()!;
            }
        }

        oldValueToDispose.TryDispose();
        return result;
    }
    private TValue? SetItemValue(ExpiringCacheItem<TValue> item, TValue? value, int? expire = null)
    {
        var oldValue = item.Value;
        item.Set(value, expire ?? defaultExpire);
        return tryDispose && !ReferenceEquals(oldValue, value) ? oldValue : default;
    }

    /// <summary>每个工厂只发布一次；失效后仍将结果交给等待者，未接纳值由调用者负责释放。</summary>
    private TValue? SetFactoryValue(TKey key, TValue? value, object factory)
    {
        TValue? result;
        TValue? valueToDispose = default;
        lock (_gate)
        {
            var current = factory is Lazy<TValue?> sync
                ? _syncGetOrAddValues?.TryGetValue(key, out var syncState) == true && ReferenceEquals(syncState, sync)
                : _asyncGetOrAddValues?.TryGetValue(key, out var asyncState) == true && ReferenceEquals(asyncState, factory);
            if (_disposed || !current) return value;
            if (_dict.TryGetValue(key, out var item) && item != null)
            {
                if (!item.Expired)
                {
                    result = item.Visit();
                    if (tryDispose && !ReferenceEquals(result, value))
                        valueToDispose = value;
                }
                else
                {
                    valueToDispose = SetItemValue(item, value);
                    result = item.Visit();
                }
            }
            else
            {
                var newItem = new ExpiringCacheItem<TValue>(value, defaultExpire);
                if (_dict.TryAdd(key, newItem))
                {
                    result = newItem.Visit();
                }
                else
                {
                    if (tryDispose)
                        valueToDispose = value;

                    result = TryGetValue(key, out var existing) ? existing : default;
                }
            }
        }

        valueToDispose.TryDispose();
        return result;
    }

    /// <summary>并发首次访问只发布一份同步工厂协调表，后续访问复用已发布实例。</summary>
    private ConcurrentDictionary<TKey, Lazy<TValue?>> GetSyncFactories()
    {
        var factories = Volatile.Read(ref _syncGetOrAddValues);
        if (factories != null) return factories;
        var created = new ConcurrentDictionary<TKey, Lazy<TValue?>>(comparer);
        return Interlocked.CompareExchange(ref _syncGetOrAddValues, created, null) ?? created;
    }

    /// <summary>并发首次访问只发布一份异步工厂协调表，不在缓存命中路径创建协调对象。</summary>
    private ConcurrentDictionary<TKey, Lazy<Task<TValue?>>> GetAsyncFactories()
    {
        var factories = Volatile.Read(ref _asyncGetOrAddValues);
        if (factories != null) return factories;
        var created = new ConcurrentDictionary<TKey, Lazy<Task<TValue?>>>(comparer);
        return Interlocked.CompareExchange(ref _asyncGetOrAddValues, created, null) ?? created;
    }

    /// <summary>缺测登记时才捕获工厂和身份，命中入口不分配闭包。</summary>
    private Lazy<TValue?> CreateSyncFactory(TKey key, Func<TKey, TValue?> func)
    {
        Lazy<TValue?>? factory = null;
        factory = new Lazy<TValue?>(() => SetFactoryValue(key, func(key), factory!));
        return factory;
    }

    /// <summary>异步工厂及发布共用同一身份，捕获状态仅在首次缺测时创建。</summary>
    private Lazy<Task<TValue?>> CreateAsyncFactory(TKey key, Func<TKey, Task<TValue?>> func)
    {
        Lazy<Task<TValue?>>? factory = null;
        factory = new Lazy<Task<TValue?>>(() => CompleteFactoryAsync(key, func, factory!));
        return factory;
    }

    /// <summary>无参同步工厂仅在缓存缺测后适配，命中不创建委托。</summary>
    private static Func<TKey, TValue?> BindFactory(Func<TValue?> func) => _ => func();

    /// <summary>无参异步工厂仅在缓存缺测后适配，返回任务继续由原工厂拥有。</summary>
    private static Func<TKey, Task<TValue?>> BindFactory(Func<Task<TValue?>> func) => _ => func();

    /// <summary>共享异步计算及发布任务，避免多个等待者重复处理同一未接纳值。</summary>
    private async Task<TValue?> CompleteFactoryAsync(TKey key, Func<TKey, Task<TValue?>> func, object factory)
        => SetFactoryValue(key, await func(key).ConfigureAwait(false), factory);

    /// <summary>清空缓存并撤销在途工厂的发布资格；迟到结果归原调用者，自动清理继续运行。</summary>
    public void Clear()
    {
        NonBlockingDictionary<TKey, ExpiringCacheItem<TValue>> data;
        lock (_gate)
        {
            data = _dict;
            _dict = new(comparer);
            _syncGetOrAddValues?.Clear();
            _asyncGetOrAddValues?.Clear();
        }

        if (tryDispose)
            foreach (var item in data)
            {
                item.Value?.Value?.TryDispose();
            }
        data.Clear();
    }
    private void TimerClear(object? state)
    {
        List<TValue?>? valuesToDispose = null;
        lock (_gate)
        {
            var dic = _dict;
            if (dic.IsEmpty) return;

            // 60分钟之内过期的数据，进入LRU淘汰
            var now = Runtime.TickCount64;

            // 这里先计算，性能很重要
            using var toDels = new ValueListBuilder<TKey>();
            foreach (var item in dic)
            {
                // 已过期，准备删除
                var ci = item.Value;
                if (ci.ExpiredTime <= now)
                    toDels.Add(item.Key);
            }

            // 确认删除
            foreach (var item in toDels.AsSpan())
            {
                if (_dict.TryRemove(item, out var data) && tryDispose)
                {
                    valuesToDispose ??= [];
                    valuesToDispose.Add(data.Value);
                }
            }
        }

        if (valuesToDispose != null)
        {
            foreach (var value in valuesToDispose)
            {
                value.TryDispose();
            }
        }
    }

    /// <summary>
    /// 释放资源。
    /// </summary>
    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
        }
        _cleanupTimer.Dispose();
        Clear();
    }
}

