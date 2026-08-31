using System.Collections.Concurrent;
using System.ComponentModel;

using TouchSocket.Core;

using TUtility.Log;

namespace TUtility.Caching;

/// <summary>
/// 泛型缓存键事件参数。
/// </summary>
/// <typeparam name="TKey">键类型。</typeparam>
public class GenericKeyEventArgs<TKey> : CancelEventArgs where TKey : notnull
{
    /// <summary>
    /// 缓存键。
    /// </summary>
    public TKey Key { get; set; } = default!;
}

/// <summary>
/// 泛型内存缓存。
/// </summary>
/// <typeparam name="TKey">键类型。</typeparam>
/// <typeparam name="TValue">值类型。</typeparam>
public class MemoryCache<TKey, TValue> : SafetyDestructionDisposableObject where TKey : notnull
{
    #region 属性

    /// <summary>
    /// 缓存核心。
    /// </summary>
    protected NonBlockingDictionary<TKey, CacheItem> _cache;
    /// <summary>
    /// 相等比较器。
    /// </summary>
    protected readonly IEqualityComparer<TKey>? _comparer;
    /// <summary>
    /// 锁对象。
    /// </summary>
    protected object lockThis = new();

    /// <summary>
    /// 容量。容量超标时，采用LRU机制删除，默认100_000。
    /// </summary>
    public Int32 Capacity { get; set; } = 100_000;

    /// <summary>
    /// 定时清理时间，默认60秒。
    /// </summary>
    public Int32 Period { get; set; } = 60;

    /// <summary>
    /// 缓存键过期事件。
    /// </summary>
    public event EventHandler<GenericKeyEventArgs<TKey>>? KeyExpired;

    #endregion

    #region 缓存属性

    internal Int32 _count;
    /// <summary>
    /// 缓存项数量。
    /// </summary>
    public Int32 Count => _count;

    /// <summary>
    /// 所有键。
    /// </summary>
    public ICollection<TKey> Keys => _cache.Keys;

    #endregion

    #region 构造

    /// <summary>
    /// 初始化 MemoryCache 类。
    /// </summary>
    public MemoryCache() : this(null) { }

    /// <summary>
    /// 初始化 MemoryCache 类。
    /// </summary>
    /// <param name="comparer">相等比较器。</param>
    public MemoryCache(IEqualityComparer<TKey>? comparer)
    {
        _comparer = comparer;
        _cache = new NonBlockingDictionary<TKey, CacheItem>(comparer);
        Name = $"{GetType().Name}<{typeof(TKey).Name}, {typeof(TValue).Name}>";
        Init();
    }

    /// <summary>
    /// 安全释放资源。
    /// </summary>
    /// <param name="disposing">是否释放。</param>
    protected override void SafetyDispose(bool disposing)
    {
        _clearTimer?.SafeDispose();
        _clearTimer = null;
    }

    #endregion

    #region 初始化

    /// <summary>
    /// 初始化配置。
    /// </summary>
    public void Init()
    {
        if (_clearTimer == null)
        {
            var period = Period;
            _clearTimer = new TimerX(RemoveNotAlive, null, 10 * 1000, period * 1000) { Async = true };
        }
    }

    #endregion

    #region 基本操作

    /// <summary>
    /// 是否包含缓存项。
    /// </summary>
    /// <param name="key">键。</param>
    /// <returns>是否包含。</returns>
    public Boolean ContainsKey(TKey key) => _cache.TryGetValue(key, out var item) && item?.Expired == false;

    /// <summary>
    /// 添加缓存项，已存在时更新。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="value">值。</param>
    /// <param name="expire">过期时间，秒。</param>
    /// <returns>是否成功。</returns>
    public Boolean Set(TKey key, TValue? value, Int32 expire = -1)
    {
        if (expire < 0) expire = Expire;

        CacheItem? item = null;
        do
        {
            if (_cache.TryGetValue(key, out item) && item != null)
            {
                item.Set(value, expire);
                return true;
            }

            item ??= new CacheItem(value, expire);
        } while (!_cache.TryAdd(key, item));

        Interlocked.Increment(ref _count);

        return true;
    }

    /// <summary>
    /// 获取缓存项，不存在时返回默认值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <returns>值。</returns>
    public TValue? Get(TKey key)
    {
        if (!_cache.TryGetValue(key, out var item) || item?.Expired != false) return default;

        return item.Visit();
    }

    /// <summary>
    /// 移除缓存项。
    /// </summary>
    /// <param name="key">键。</param>
    /// <returns>实际移除个数。</returns>
    public Int32 Remove(TKey key)
    {
        var count = 0;

        if (_cache.TryRemove(key, out _))
        {
            count++;
            Interlocked.Decrement(ref _count);
        }

        return count;
    }

    /// <summary>
    /// 批量移除缓存项。
    /// </summary>
    /// <param name="keys">键集合。</param>
    /// <returns>实际移除个数。</returns>
    public Int32 Remove(params TKey[] keys)
    {
        var count = 0;
        foreach (var k in keys)
        {
            if (_cache.TryRemove(k, out _))
            {
                count++;
                Interlocked.Decrement(ref _count);
            }
        }
        return count;
    }

    /// <summary>
    /// 清空所有缓存项。
    /// </summary>
    public void Clear()
    {
        _cache.Clear();
        _count = 0;
    }

    /// <summary>
    /// 设置缓存项有效期。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="expire">过期时间。</param>
    /// <returns>设置是否成功。</returns>
    public Boolean SetExpire(TKey key, TimeSpan expire)
    {
        if (!_cache.TryGetValue(key, out var item) || item == null) return false;

        item.SetExpire(expire);

        return true;
    }

    /// <summary>
    /// 获取缓存项有效期，不存在时返回Zero。
    /// </summary>
    /// <param name="key">键。</param>
    /// <returns>过期时间。</returns>
    public TimeSpan GetExpire(TKey key)
    {
        if (!_cache.TryGetValue(key, out var item) || item == null) return TimeSpan.Zero;

        return TimeSpan.FromMilliseconds(item.ExpiredTime - Runtime.TickCount64);
    }

    #endregion

    #region 高级操作

    /// <summary>
    /// 添加，已存在时不更新，常用于锁争夺。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="value">值。</param>
    /// <param name="expire">过期时间，秒。</param>
    /// <returns>是否成功。</returns>
    public Boolean Add(TKey key, TValue value, Int32 expire = -1)
    {
        if (expire < 0) expire = Expire;

        CacheItem? item = null;
        do
        {
            if (_cache.TryGetValue(key, out item) && item != null)
            {
                if (!item.Expired) return false;

                item.Set(value, expire);

                return true;
            }

            item ??= new CacheItem(value, expire);
        } while (!_cache.TryAdd(key, item));

        Interlocked.Increment(ref _count);

        return true;
    }

    /// <summary>
    /// 设置新值并获取旧值，原子操作。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="value">值。</param>
    /// <returns>旧值。</returns>
    public TValue? Replace(TKey key, TValue value)
    {
        var expire = Expire;

        CacheItem? item = null;
        do
        {
            if (_cache.TryGetValue(key, out item) && item != null)
            {
                var rs = item.Visit();
                if (item.Expired) rs = default;

                item.Set(value, expire);

                return rs;
            }

            item ??= new CacheItem(value, expire);
        } while (!_cache.TryAdd(key, item));

        Interlocked.Increment(ref _count);

        return default;
    }

    /// <summary>
    /// 尝试获取指定键，返回是否包含值。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="value">值。</param>
    /// <returns>是否包含值。</returns>
    public Boolean TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value)
    {
        value = default;

        if (!_cache.TryGetValue(key, out var item) || item == null) return false;

        value = item.Visit();

        return !item.Expired;
    }

    /// <summary>
    /// 获取 或 添加 缓存数据，在数据不存在时执行委托请求数据。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="callback">回调函数。</param>
    /// <param name="expire">过期时间，秒。</param>
    /// <returns>值。</returns>
    public TValue? GetOrAdd(TKey key, Func<TKey, TValue> callback, Int32 expire = -1)
    {
        if (expire < 0) expire = Expire;

        CacheItem? item = null;
        do
        {
            if (_cache.TryGetValue(key, out item) && item != null) return item.Visit();

            item ??= new CacheItem(callback(key), expire);
        } while (!_cache.TryAdd(key, item));

        Interlocked.Increment(ref _count);

        return item.Visit();
    }

    #endregion

    #region 缓存项

    /// <summary>
    /// 缓存项。
    /// </summary>
    public class CacheItem
    {
        private TValue? _value;

        /// <summary>
        /// 数值。
        /// </summary>
        public TValue? Value => _value;

        /// <summary>
        /// 过期时间。系统启动以来的毫秒数。
        /// </summary>
        public Int64 ExpiredTime { get; set; }

        /// <summary>
        /// 是否过期。
        /// </summary>
        public Boolean Expired => ExpiredTime <= Runtime.TickCount64;

        /// <summary>
        /// 访问时间。
        /// </summary>
        public Int64 VisitTime { get; private set; }

        /// <summary>
        /// 构造缓存项。
        /// </summary>
        /// <param name="value">值。</param>
        /// <param name="expire">过期时间，秒。</param>
        public CacheItem(TValue? value, Int32 expire) => Set(value, expire);

        /// <summary>
        /// 设置数值和过期时间。
        /// </summary>
        /// <param name="value">值。</param>
        /// <param name="expire">过期时间，秒。</param>
        public void Set(TValue? value, Int32 expire)
        {
            _value = value;

            var now = VisitTime = Runtime.TickCount64;
            if (expire <= 0)
                ExpiredTime = Int64.MaxValue;
            else
                ExpiredTime = now + expire * 1000L;
        }

        /// <summary>
        /// 设置数值和过期时间。
        /// </summary>
        /// <param name="value">值。</param>
        /// <param name="expire">过期时间。</param>
        public void Set(TValue? value, TimeSpan expire)
        {
            _value = value;
            SetExpire(expire);
        }

        /// <summary>
        /// 设置过期时间。
        /// </summary>
        /// <param name="expire">过期时间。</param>
        public void SetExpire(TimeSpan expire)
        {
            var now = VisitTime = Runtime.TickCount64;
            if (expire == TimeSpan.Zero)
                ExpiredTime = Int64.MaxValue;
            else
                ExpiredTime = now + (Int64)expire.TotalMilliseconds;
        }

        /// <summary>
        /// 更新访问时间并返回数值。
        /// </summary>
        /// <returns>值。</returns>
        public TValue? Visit()
        {
            VisitTime = Runtime.TickCount64;
            return _value;
        }
    }

    #endregion

    #region 清理过期缓存

    private TimerX? _clearTimer;

    internal void RemoveNotAlive(Object? state)
    {
        var tx = _clearTimer;
        if (tx != null) tx.Period = Period * 1000;

        var dic = _cache;
        if (_count == 0 && dic.IsEmpty) return;

        var slist = new SortedList<Int64, IList<TKey>>();
        var collectLru = Capacity > 0 && _count > Capacity;

        var now = Runtime.TickCount64;
        var k = 0;

        var toDels = new List<TKey>();
        foreach (var item in dic)
        {
            var ci = item.Value;
            if (ci.ExpiredTime <= now)
                toDels.Add(item.Key);
            else
            {
                k++;

                if (collectLru)
                {
                    if (!slist.TryGetValue(ci.VisitTime, out var ss))
                        slist.Add(ci.VisitTime, ss = []);

                    ss.Add(item.Key);
                }
            }
        }

        if (Capacity > 0 && k > Capacity)
        {
            if (slist.Count == 0)
            {
                foreach (var item in dic)
                {
                    var ci = item.Value;
                    if (ci.ExpiredTime <= now) continue;

                    if (!slist.TryGetValue(ci.VisitTime, out var ss))
                        slist.Add(ci.VisitTime, ss = []);

                    ss.Add(item.Key);
                }
            }

            var over = k - Capacity;
            for (var i = 0; i < slist.Count && over > 0; i++)
            {
                var ss = slist.Values[i];
                if (ss?.Count > 0)
                {
                    foreach (var item in ss)
                    {
                        if (over <= 0) break;

                        toDels.Add(item);
                        over--;
                        k--;
                    }
                }
            }

            XTrace.Write(string.Format("[{0}] full, {1:n0}>{2:n0}, deleted [{3:n0}] items", Name, k, Capacity, toDels.Count), LogLevel.Debug);
        }

        foreach (var item in toDels)
        {
            if (OnExpire(item))
                _cache.TryRemove(item, out _);
        }

        _count = k;
    }

    /// <summary>
    /// 缓存过期。
    /// </summary>
    /// <param name="key">键。</param>
    /// <returns>是否移除。</returns>
    protected virtual Boolean OnExpire(TKey key)
    {
        var e = new GenericKeyEventArgs<TKey> { Key = key, Cancel = false };
        KeyExpired?.Invoke(this, e);

        return !e.Cancel;
    }

    #endregion

    #region 属性

    /// <summary>
    /// 名称。
    /// </summary>
    public String Name { get; set; }

    /// <summary>
    /// 默认过期时间。避免Set操作时没有设置过期时间，默认3600秒。
    /// </summary>
    public Int32 Expire { get; set; } = 3600;

    /// <summary>
    /// 获取和设置缓存，使用默认过期时间。
    /// </summary>
    /// <param name="key">键。</param>
    /// <returns>值。</returns>
    public TValue? this[TKey key]
    {
        get => Get(key);
        set => Set(key, value);
    }

    /// <summary>
    /// 设置缓存项。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="value">值。</param>
    /// <param name="expire">过期时间。</param>
    /// <returns>是否成功。</returns>
    public Boolean Set(TKey key, TValue value, TimeSpan expire) => Set(key, value, (Int32)expire.TotalSeconds);

    #endregion

    #region 批量操作

    /// <summary>
    /// 批量获取缓存项。
    /// </summary>
    /// <param name="keys">键集合。</param>
    /// <returns>字典。</returns>
    public Dictionary<TKey, TValue?> GetAll(IEnumerable<TKey> keys)
    {
        var result = new Dictionary<TKey, TValue?>();
        foreach (var key in keys)
        {
            result[key] = Get(key);
        }
        return result;
    }

    /// <summary>
    /// 批量设置缓存项。
    /// </summary>
    /// <param name="items">键值对集合。</param>
    /// <param name="expire">过期时间，秒。</param>
    /// <returns>设置个数。</returns>
    public Int32 SetAll(IEnumerable<KeyValuePair<TKey, TValue>> items, Int32 expire = -1)
    {
        var count = 0;
        foreach (var item in items)
        {
            if (Set(item.Key, item.Value, expire))
                count++;
        }
        return count;
    }

    #endregion

    #region Hash集合操作

    /// <summary>
    /// 哈希缓存。
    /// </summary>
    protected NonBlockingDictionary<TKey, NonBlockingDictionary<string, TValue>> _hashCache = new();

    /// <summary>
    /// 添加哈希项。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="hashKey">哈希键。</param>
    /// <param name="value">值。</param>
    public void HashAdd(TKey key, string hashKey, TValue value)
    {
        lock (lockThis)
        {
            if (!_hashCache.TryGetValue(key, out var dict))
            {
                dict = new NonBlockingDictionary<string, TValue>();
                _hashCache[key] = dict;
            }
            dict[hashKey] = value;
        }
    }

    /// <summary>
    /// 设置哈希项。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="dic">字典。</param>
    /// <returns>是否成功。</returns>
    public Boolean HashSet(TKey key, Dictionary<string, TValue> dic)
    {
        lock (lockThis)
        {
            if (!_hashCache.TryGetValue(key, out var dict))
            {
                dict = new NonBlockingDictionary<string, TValue>();
                _hashCache[key] = dict;
            }
            foreach (var it in dic)
            {
                dict[it.Key] = it.Value;
            }
            return true;
        }
    }

    /// <summary>
    /// 删除哈希项。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="fields">字段列表。</param>
    /// <returns>删除个数。</returns>
    public Int32 HashDel(TKey key, params string[] fields)
    {
        var result = 0;
        if (!_hashCache.TryGetValue(key, out var exist))
            return 0;

        foreach (var field in fields)
        {
            if (field != null && exist.TryRemove(field, out _))
            {
                result++;
            }
        }
        return result;
    }

    /// <summary>
    /// 获取哈希项。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="fields">字段列表。</param>
    /// <returns>值列表。</returns>
    public List<TValue?> HashGet(TKey key, params string[] fields)
    {
        var list = new List<TValue?>();
        if (!_hashCache.TryGetValue(key, out var exist))
        {
            for (int i = 0; i < fields.Length; i++)
                list.Add(default);
            return list;
        }

        foreach (var field in fields)
        {
            if (exist.TryGetValue(field, out var data))
                list.Add(data);
            else
                list.Add(default);
        }
        return list;
    }

    /// <summary>
    /// 获取单个哈希项。
    /// </summary>
    /// <param name="key">键。</param>
    /// <param name="field">字段。</param>
    /// <returns>值。</returns>
    public TValue? HashGetOne(TKey key, string field)
    {
        if (!_hashCache.TryGetValue(key, out var exist))
            return default;

        exist.TryGetValue(field, out var result);
        return result;
    }

    /// <summary>
    /// 获取所有哈希项。
    /// </summary>
    /// <param name="key">键。</param>
    /// <returns>字典。</returns>
    public IDictionary<string, TValue>? HashGetAll(TKey key)
    {
        if (!_hashCache.TryGetValue(key, out var exist))
            return null;

        return new Dictionary<string, TValue>(exist);
    }

    /// <summary>
    /// 移除哈希。
    /// </summary>
    /// <param name="key">键。</param>
    /// <returns>删除个数。</returns>
    public Int32 HashRemove(TKey key)
    {
        if (_hashCache.TryRemove(key, out _))
            return 1;
        return 0;
    }

    #endregion

    #region 模式匹配删除

    /// <summary>
    /// 按条件删除。
    /// </summary>
    /// <param name="predicate">条件。</param>
    /// <returns>删除个数。</returns>
    public Int64 DelByPattern(Func<TKey, Boolean> predicate)
    {
        var keys = Keys;
        Int64 count = 0;
        foreach (var item in keys)
        {
            if (predicate(item))
                count += Remove(item);
        }
        return count;
    }

    #endregion
}
