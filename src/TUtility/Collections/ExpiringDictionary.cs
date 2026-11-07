using System.Collections.Concurrent;

namespace TUtility;

/// <summary>
/// 过期字典。支持自动过期清理的字典实现
/// </summary>
/// <typeparam name="TKey">键类型。</typeparam>
/// <typeparam name="TValue">值类型。</typeparam>
public class ExpiringDictionary<TKey, TValue> : IDisposable where TKey : notnull
{
    /// <summary>缓存项</summary>
    public class CacheItem
    {
        private TValue? _value;
        /// <summary>数值</summary>
        public TValue? Value { get => _value; }

        /// <summary>过期时间。系统启动以来的毫秒数</summary>
        public Int64 ExpiredTime { get; set; }

        /// <summary>是否过期</summary>
        public Boolean Expired => ExpiredTime <= Runtime.TickCount64;

        /// <summary>访问时间</summary>
        public Int64 VisitTime { get; private set; }

        /// <summary>构造缓存项</summary>
        /// <param name="value"></param>
        /// <param name="expire"></param>
        public CacheItem(TValue? value, Int32 expire) => Set(value, expire);

        /// <summary>设置数值和过期时间</summary>
        /// <param name="value"></param>
        /// <param name="expire">过期时间，秒</param>
        public void Set(TValue? value, Int32 expire)
        {
            _value = value;

            var now = VisitTime = Runtime.TickCount64;
            if (expire <= 0)
                ExpiredTime = Int64.MaxValue;
            else
                ExpiredTime = now + expire * 1000L;
        }

        /// <summary>更新访问时间并返回数值</summary>
        /// <returns></returns>
        public TValue? Visit()
        {
            VisitTime = Runtime.TickCount64;
            var rs = _value;
            if (rs == null) return default;

            return rs;
        }
    }
    private volatile NonBlockingDictionary<TKey, CacheItem> _dict;

    private readonly TimerX _cleanupTimer;
    private readonly object _gate = new();
    /// <summary>同步工厂首次缺测时才创建协调表，普通字典读写不承担其初始化开销。</summary>
    private ConcurrentDictionary<TKey, SyncFactoryState>? _syncGetOrAddValues;
    /// <summary>异步工厂首次缺测时才创建协调表，同步使用场景不保留异步协调状态。</summary>
    private ConcurrentDictionary<TKey, AsyncFactoryState>? _asyncGetOrAddValues;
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
        _dict = new NonBlockingDictionary<TKey, CacheItem>(comparer);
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
                result = _dict.TryAdd(key, new CacheItem(value, defaultExpire));
            }
        }

        oldValueToDispose.TryDispose();
        return result;
    }

    /// <summary>直接写入值并重置有效期，按配置在锁外释放旧值，重复写入同一实例不会释放该实例。</summary>
    /// <param name="key">缓存键。</param>
    /// <param name="value">由调用方完成构造的新值。</param>
    public void Set(TKey key, TValue value)
    {
        TValue? oldValueToDispose = default;
        lock (_gate)
        {
            if (_dict.TryGetValue(key, out var item) && item != null)
                oldValueToDispose = SetItemValue(item, value);
            else
                _dict.TryAdd(key, new CacheItem(value, defaultExpire));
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

        var factories = GetSyncFactories();
        var state = factories.GetOrAdd(key, static _ => new SyncFactoryState());
        try
        {
            return SetFactoryValue(key, state.GetValue(key, func))!;
        }
        finally
        {
            factories.TryRemove(new KeyValuePair<TKey, SyncFactoryState>(key, state));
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

        var factories = GetAsyncFactories();
        var state = factories.GetOrAdd(key, static _ => new AsyncFactoryState());
        try
        {
            return SetFactoryValue(key, await state.GetValue(key, func).ConfigureAwait(false))!;
        }
        finally
        {
            factories.TryRemove(new KeyValuePair<TKey, AsyncFactoryState>(key, state));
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

        var factories = GetSyncFactories();
        var state = factories.GetOrAdd(key, static _ => new SyncFactoryState());
        try
        {
            return SetFactoryValue(key, state.GetValue(func))!;
        }
        finally
        {
            factories.TryRemove(new KeyValuePair<TKey, SyncFactoryState>(key, state));
        }
    }

    /// <summary>
    /// 获取或添加值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="func">值工厂函数。</param>
    /// <returns>获取或添加的值。</returns>
    public async Task<TValue> GetOrAdd(TKey key, Func<Task<TValue?>> func)
    {
        ArgumentNullException.ThrowIfNull(func);

        if (TryGetValue(key, out var value)) return value!;

        var factories = GetAsyncFactories();
        var state = factories.GetOrAdd(key, static _ => new AsyncFactoryState());
        try
        {
            return SetFactoryValue(key, await state.GetValue(func).ConfigureAwait(false))!;
        }
        finally
        {
            factories.TryRemove(new KeyValuePair<TKey, AsyncFactoryState>(key, state));
        }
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
                item = new CacheItem(addValueFactory(key), defaultExpire);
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
                item = new CacheItem(addValueFactory, defaultExpire);
                _dict.TryAdd(key, item);
                result = item.Visit()!;
            }
        }

        oldValueToDispose.TryDispose();
        return result;
    }
    private TValue? SetItemValue(CacheItem item, TValue? value)
    {
        var oldValue = item.Value;
        item.Set(value, defaultExpire);
        return tryDispose && !ReferenceEquals(oldValue, value) ? oldValue : default;
    }

    private TValue? SetFactoryValue(TKey key, TValue? value)
    {
        TValue? result;
        TValue? valueToDispose = default;
        lock (_gate)
        {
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
                var newItem = new CacheItem(value, defaultExpire);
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
    private ConcurrentDictionary<TKey, SyncFactoryState> GetSyncFactories()
    {
        var factories = Volatile.Read(ref _syncGetOrAddValues);
        if (factories != null) return factories;
        var created = new ConcurrentDictionary<TKey, SyncFactoryState>(comparer);
        return Interlocked.CompareExchange(ref _syncGetOrAddValues, created, null) ?? created;
    }

    /// <summary>并发首次访问只发布一份异步工厂协调表，不在缓存命中路径创建协调对象。</summary>
    private ConcurrentDictionary<TKey, AsyncFactoryState> GetAsyncFactories()
    {
        var factories = Volatile.Read(ref _asyncGetOrAddValues);
        if (factories != null) return factories;
        var created = new ConcurrentDictionary<TKey, AsyncFactoryState>(comparer);
        return Interlocked.CompareExchange(ref _asyncGetOrAddValues, created, null) ?? created;
    }

    private sealed class SyncFactoryState
    {
        private readonly object _syncRoot = new();
        private bool _hasValue;
        private TValue? _value;

        public TValue? GetValue(TKey key, Func<TKey, TValue?> func)
        {
            lock (_syncRoot)
            {
                if (!_hasValue)
                {
                    _value = func(key);
                    _hasValue = true;
                }

                return _value;
            }
        }

        public TValue? GetValue(Func<TValue?> func)
        {
            lock (_syncRoot)
            {
                if (!_hasValue)
                {
                    _value = func();
                    _hasValue = true;
                }

                return _value;
            }
        }
    }

    private sealed class AsyncFactoryState
    {
        private readonly object _syncRoot = new();
        private Task<TValue?>? _task;

        public Task<TValue?> GetValue(TKey key, Func<TKey, Task<TValue?>> func)
        {
            lock (_syncRoot)
            {
                return _task ??= func(key);
            }
        }

        public Task<TValue?> GetValue(Func<Task<TValue?>> func)
        {
            lock (_syncRoot)
            {
                return _task ??= func();
            }
        }
    }

    /// <summary>清空缓存项并按配置释放值，不停止字典的自动过期清理。</summary>
    public void Clear()
    {
        NonBlockingDictionary<TKey, CacheItem> data;
        lock (_gate)
        {
            data = _dict;
            _dict = new(comparer);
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
        _cleanupTimer.Dispose();
        Clear();
    }
}

