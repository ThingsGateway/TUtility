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
        if (_dict.TryGetValue(key, out var item))
        {
            if (!item.Expired) return false;
            item.Set(value, defaultExpire);
            return true;
        }
        return _dict.TryAdd(key, new CacheItem(value, defaultExpire));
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
    /// 尝试获取指定键的值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="value">获取到的值。</param>
    /// <returns>如果获取成功且未过期，则为 true；否则为 false。</returns>
    public bool TryGetValue(TKey key, [NotNullWhen(true)] out TValue? value)
    {
        value = default;

        if (!_dict.TryGetValue(key, out var item) || item == null) return false;

        value = item.Visit();

        return !item.Expired;
    }

    /// <summary>
    /// 获取或添加值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="func">值工厂函数。</param>
    /// <returns>获取或添加的值。</returns>
    public TValue GetOrAdd(TKey key, Func<TKey, TValue?> func)
    {
        CacheItem? item = null;
        if (_dict.TryGetValue(key, out item) && item != null && !item.Expired)
            return item.Visit()!;

        var newItem = new CacheItem(func(key), defaultExpire);

        do
        {
            if (_dict.TryGetValue(key, out item) && item != null)
            {
                if (!item.Expired)
                    return item.Visit()!;
                else
                    TryRemove(key);
            }
        }
        while (!_dict.TryAdd(key, newItem));

        return newItem.Visit()!;
    }
    /// <summary>
    /// 获取或添加值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="func">值工厂函数。</param>
    /// <returns>获取或添加的值。</returns>
    public async Task<TValue> GetOrAdd(TKey key, Func<TKey, Task<TValue?>> func)
    {
        CacheItem? item = null;
        if (_dict.TryGetValue(key, out item) && item != null && !item.Expired)
            return item.Visit()!;

        var newItem = new CacheItem(await func(key).ConfigureAwait(false), defaultExpire);

        do
        {
            if (_dict.TryGetValue(key, out item) && item != null)
            {
                if (!item.Expired)
                    return item.Visit()!;
                else
                    TryRemove(key);
            }
        }
        while (!_dict.TryAdd(key, newItem));

        return newItem.Visit()!;
    }
    /// <summary>
    /// 获取或添加值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="func">值工厂函数。</param>
    /// <returns>获取或添加的值。</returns>
    public TValue GetOrAdd(TKey key, Func<TValue?> func)
    {
        CacheItem? item = null;
        if (_dict.TryGetValue(key, out item) && item != null && !item.Expired)
            return item.Visit()!;

        var newItem = new CacheItem(func(), defaultExpire);

        do
        {
            if (_dict.TryGetValue(key, out item) && item != null)
            {
                if (!item.Expired)
                    return item.Visit()!;
                else
                    TryRemove(key);
            }
        }
        while (!_dict.TryAdd(key, newItem));

        return newItem.Visit()!;
    }

    /// <summary>
    /// 获取或添加值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="func">值工厂函数。</param>
    /// <returns>获取或添加的值。</returns>
    public async Task<TValue> GetOrAdd(TKey key, Func<Task<TValue?>> func)
    {
        CacheItem? item = null;
        if (_dict.TryGetValue(key, out item) && item != null && !item.Expired)
            return item.Visit()!;

        var newItem = new CacheItem(await func().ConfigureAwait(false), defaultExpire);

        do
        {
            if (_dict.TryGetValue(key, out item) && item != null)
            {
                if (!item.Expired)
                    return item.Visit()!;
                else
                    TryRemove(key);
            }
        }
        while (!_dict.TryAdd(key, newItem));

        return newItem.Visit()!;
    }

    /// <summary>
    /// 尝试移除指定键。
    /// </summary>
    /// <param name="key">键。</param>
    /// <returns>如果移除成功，则为 true；否则为 false。</returns>
    public bool TryRemove(TKey key)
    {
        var result = _dict.TryRemove(key, out var data);
        data?.Value.TryDispose();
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
        if (_dict.TryGetValue(key, out var item) && item != null)
        {
            if (item.Expired)
            {
                item.Set(addValueFactory(key), defaultExpire);
                return item.Visit()!;
            }
            item.Set(updateValueFactory(key, item.Visit()!), defaultExpire);
            return item.Visit()!;
        }
        item ??= new CacheItem(addValueFactory(key), defaultExpire);
        _dict.TryAdd(key, item);
        return item.Visit()!;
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
        if (_dict.TryGetValue(key, out var item) && item != null)
        {
            if (item.Expired)
            {
                item.Set(addValueFactory, defaultExpire);
                return item.Visit()!;
            }
            item.Set(updateValueFactory(key, item.Visit()!), defaultExpire);
            return item.Visit()!;
        }
        item ??= new CacheItem(addValueFactory, defaultExpire);
        _dict.TryAdd(key, item);
        return item.Visit()!;
    }
    private void Clear()
    {
        var data = _dict;
        _dict = new(comparer);

        foreach (var item in data)
        {
            item.Value?.Value?.TryDispose();
        }
        data.Clear();
    }
    private void TimerClear(object? state)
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
            _dict.TryRemove(item, out var data);
            if (tryDispose)
                data?.Value.TryDispose();
        }
    }

    /// <summary>
    /// 释放资源。
    /// </summary>
    public void Dispose()
    {
        Clear();
        _cleanupTimer.Dispose();
    }
}

