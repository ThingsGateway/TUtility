using System.Collections.Concurrent;
using System.ComponentModel;

using TouchSocket.Core;

using TUtility.Log;

namespace TUtility.Caching;

/// <summary>缓存键事件参数</summary>
public class KeyEventArgs : CancelEventArgs
{
    /// <summary>缓存键</summary>
    public String Key { get; set; } = null!;
}

/// <summary>内存缓存。并行字典实现，峰值性能10亿ops</summary>
public class MemoryCache : SafetyDestructionDisposableObject
{

    /// <summary>
    /// 返回字符串表示。
    /// </summary>
    /// <returns>字符串。</returns>
    public override String ToString() => Name;

    /// <summary>
    /// 锁对象。
    /// </summary>
    protected object lockThis = new();


    #region 属性
    /// <summary>缓存核心</summary>
    protected NonBlockingDictionary<String, CacheItem> _cache = new();

    /// <summary>容量。容量超标时，采用LRU机制删除，默认100_000</summary>
    public Int32 Capacity { get; set; } = 100_000;

    /// <summary>定时清理时间，默认60秒</summary>
    public Int32 Period { get; set; } = 60;

    /// <summary>缓存键过期</summary>
    public event EventHandler<KeyEventArgs>? KeyExpired;
    #endregion

    /// <summary>默认缓存</summary>
    public static MemoryCache Instance { get; set; } = new MemoryCache();

    /// <summary>实例化一个内存字典缓存</summary>
    public MemoryCache()
    {
        Name = GetType().Name.TrimEnd("Cache").ToString();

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


    #region 缓存属性
    internal Int32 _count;
    /// <summary>缓存项。原子计数</summary>
    public Int32 Count => _count;

    /// <summary>所有键。实际返回只读列表新实例，数据量较大时注意性能</summary>
    public ICollection<String> Keys => _cache.Keys;
    #endregion

    #region 方法

#if !NET452

    /// <summary>返回全部</summary>
    /// <returns>只读字典。</returns>
    public IReadOnlyDictionary<string, CacheItem> GetAll() => _cache;
#endif
    /// <summary>初始化配置</summary>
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
    /// <summary>是否包含缓存项</summary>
    /// <param name="key"></param>
    /// <returns></returns>
    public Boolean ContainsKey(String key) => _cache.TryGetValue(key, out var item) && item?.Expired == false;

    /// <summary>添加缓存项，已存在时更新</summary>
    /// <typeparam name="T">值类型</typeparam>
    /// <param name="key">键</param>
    /// <param name="value">值</param>
    /// <param name="expire">过期时间，秒</param>
    /// <returns></returns>
    public Boolean Set<T>(String key, T value, Int32 expire = -1)
    {
        if (expire < 0) expire = Expire;

        //_cache.AddOrUpdate(key,
        //    k => new CacheItem(value, expire),
        //    (k, item) =>
        //    {
        //        item.Value = value;
        //        item.ExpiredTime = DateTime.Now.AddSeconds(expire);

        //        return item;
        //    });

        // 不用AddOrUpdate，避免匿名委托带来的GC损耗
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

    /// <summary>获取缓存项，不存在时返回默认值</summary>
    /// <param name="key">键</param>
    /// <returns></returns>
    [return: MaybeNull]
    public T Get<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(String key)
    {
        if (!_cache.TryGetValue(key, out var item) || item?.Expired != false) return default;

        return item.Visit<T>();
    }

    /// <summary>移除缓存项</summary>
    /// <param name="key">键</param>
    /// <returns>实际移除个数</returns>
    public Int32 Remove(String key)
    {
        var count = 0;

        if (_cache.TryRemove(key, out _))
        {
            count++;

            Interlocked.Decrement(ref _count);
        }

        return count;
    }

    /// <summary>批量移除缓存项</summary>
    /// <param name="keys">键集合</param>
    /// <returns>实际移除个数</returns>
    public Int32 Remove(params String[] keys)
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

    /// <summary>清空所有缓存项</summary>
    public void Clear()
    {
        _cache.Clear();
        _count = 0;
    }

    /// <summary>设置缓存项有效期。已过期但未移除的键会重新激活</summary>
    /// <param name="key">键</param>
    /// <param name="expire">过期时间</param>
    /// <returns>设置是否成功</returns>
    public Boolean SetExpire(String key, TimeSpan expire)
    {
        if (!_cache.TryGetValue(key, out var item) || item == null) return false;

        item.SetExpire(expire);

        return true;
    }

    /// <summary>获取缓存项有效期，不存在时返回Zero</summary>
    /// <param name="key">键</param>
    /// <returns></returns>
    public TimeSpan GetExpire(String key)
    {
        if (!_cache.TryGetValue(key, out var item) || item == null) return TimeSpan.Zero;

        return TimeSpan.FromMilliseconds(item.ExpiredTime - Runtime.TickCount64);
    }
    #endregion

    #region 高级操作
    /// <summary>添加，已存在时不更新，常用于锁争夺</summary>
    /// <typeparam name="T">值类型</typeparam>
    /// <param name="key">键</param>
    /// <param name="value">值</param>
    /// <param name="expire">过期时间，秒</param>
    /// <returns></returns>
    public Boolean Add<T>(String key, T value, Int32 expire = -1)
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

    /// <summary>设置新值并获取旧值，原子操作</summary>
    /// <typeparam name="T">值类型</typeparam>
    /// <param name="key">键</param>
    /// <param name="value">值</param>
    /// <returns></returns>
    [return: MaybeNull]
    public T Replace<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(String key, T value)
    {
        var expire = Expire;

        CacheItem? item = null;
        do
        {
            if (_cache.TryGetValue(key, out item) && item != null)
            {
                var rs = item.Visit<T>();
                // 如果已经过期，不要返回旧值
                if (item.Expired) rs = default(T);

                item.Set(value, expire);

                return (T?)rs;
            }

            item ??= new CacheItem(value, expire);
        } while (!_cache.TryAdd(key, item));

        Interlocked.Increment(ref _count);

        return default;
    }

    /// <summary>尝试获取指定键，返回是否包含值。有可能缓存项刚好是默认值，或者只是反序列化失败</summary>
    /// <remarks>
    /// 在 MemoryCache 中，如果某个key过期，在清理之前仍然可以通过TryGet访问，并且更新访问时间，避免被清理。
    /// </remarks>
    /// <typeparam name="T">值类型</typeparam>
    /// <param name="key">键</param>
    /// <param name="value">值。即使有值也不一定能够返回，可能缓存项刚好是默认值，或者只是反序列化失败</param>
    /// <returns>返回是否包含值，即使反序列化失败</returns>
    public Boolean TryGetValue<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(String key, [MaybeNullWhen(false)] out T value)
    {
        value = default;

        // 没有值，直接结束
        if (!_cache.TryGetValue(key, out var item) || item == null) return false;

        // 得到已有值
        value = item.Visit<T>();

        // 是否未过期的有效值
        return !item.Expired;
    }

    /// <summary>获取 或 添加 缓存数据，在数据不存在时执行委托请求数据</summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="key"></param>
    /// <param name="callback"></param>
    /// <param name="expire">过期时间，秒。小于0时采用默认缓存时间<seealso cref="MemoryCache.Expire"/></param>
    /// <returns></returns>
    [return: MaybeNull]
    public T GetOrAdd<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(String key, Func<String, T> callback, Int32 expire = -1)
    {
        if (expire < 0) expire = Expire;

        CacheItem? item = null;
        do
        {
            if (_cache.TryGetValue(key, out item) && item != null) return item.Visit<T>();

            item ??= new CacheItem(callback(key), expire);
        } while (!_cache.TryAdd(key, item));

        Interlocked.Increment(ref _count);

        return item.Visit<T>();
    }

    #endregion

    #region 集合操作

    /// <summary>获取哈希</summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="key"></param>
    /// <returns></returns>
    /// <exception cref="InvalidCastException"></exception>
    public IDictionary<String, T> GetDictionary<T>(String key)
    {
        var item = GetOrAddItem(key, k => new NonBlockingDictionary<String, T>());
        return item.Visit<IDictionary<String, T>>() ??
         throw new InvalidCastException($"Unable to convert the value of [{key}] to {typeof(IDictionary<String, T>)}");
    }


    /// <summary>获取 或 添加 缓存项</summary>
    /// <param name="key"></param>
    /// <param name="valueFactory"></param>
    /// <returns></returns>
    protected CacheItem GetOrAddItem(String key, Func<String, Object> valueFactory)
    {
        var expire = Expire;

        CacheItem? item = null;
        do
        {
            if (_cache.TryGetValue(key, out item) && item != null)
            {
                if (!item.Expired) return item;

                item.Set(valueFactory(key), expire);

                return item;
            }

            item ??= new CacheItem(valueFactory(key), expire);
        } while (!_cache.TryAdd(key, item));

        Interlocked.Increment(ref _count);

        return item;
    }
    #endregion

    /// <summary>缓存项</summary>
    public class CacheItem
    {
        private Object? _value;
        /// <summary>数值</summary>
        public Object? Value { get => _value; }

        /// <summary>过期时间。系统启动以来的毫秒数</summary>
        public Int64 ExpiredTime { get; set; }

        /// <summary>是否过期</summary>
        public Boolean Expired => ExpiredTime <= Runtime.TickCount64;

        /// <summary>访问时间</summary>
        public Int64 VisitTime { get; private set; }

        /// <summary>构造缓存项</summary>
        /// <param name="value"></param>
        /// <param name="expire"></param>
        public CacheItem(Object? value, Int32 expire) => Set(value, expire);

        /// <summary>设置数值和过期时间</summary>
        /// <param name="value"></param>
        /// <param name="expire">过期时间，秒</param>
        public void Set<T>(T value, Int32 expire)
        {
            _value = value;

            var now = VisitTime = Runtime.TickCount64;
            if (expire <= 0)
                ExpiredTime = Int64.MaxValue;
            else
                ExpiredTime = now + expire * 1000L;
        }

        /// <summary>设置数值和过期时间</summary>
        /// <param name="value"></param>
        /// <param name="expire">过期时间，秒</param>
        public void Set<T>(T value, TimeSpan expire)
        {

            _value = value;

            SetExpire(expire);
        }

        /// <summary>设置过期时间</summary>
        /// <param name="expire"></param>
        public void SetExpire(TimeSpan expire)
        {
            var now = VisitTime = Runtime.TickCount64;
            if (expire == TimeSpan.Zero)
                ExpiredTime = Int64.MaxValue;
            else
                ExpiredTime = now + (Int64)expire.TotalMilliseconds;
        }


        //private Boolean IsDouble() => TypeCode is TypeCode.Single or TypeCode.Double or TypeCode.Decimal;

        /// <summary>更新访问时间并返回数值</summary>
        /// <returns></returns>
        public T? Visit<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>()
        {
            VisitTime = Runtime.TickCount64;

            {
                var rs = _value;
                if (rs == null) return default;

                // 存入取出相同，大多数时候走这里
                if (rs is T t) return t;
                // 复杂类型返回空值，避免ChangeType失败抛出异常
                if (typeof(T).GetTypeCode() == TypeCode.Object) return default;

                return rs.ChangeTypeEx<T>();
            }
        }
    }


    #region 清理过期缓存
    /// <summary>清理会话计时器</summary>
    private TimerX? _clearTimer;

    /// <summary>移除过期的缓存项</summary>
    internal void RemoveNotAlive(Object? state)
    {
        var tx = _clearTimer;
        if (tx != null /*&& tx.Period == 60_000*/) tx.Period = Period * 1000;

        var dic = _cache;
        if (_count == 0 && dic.IsEmpty) return;

        // 过期时间升序，用于缓存满以后删除
        var slist = new SortedList<Int64, IList<String>>();
        // 超出个数
        var collectLru = Capacity > 0 && _count > Capacity;

        var now = Runtime.TickCount64;
        var k = 0;

        // 这里先计算，性能很重要
        var toDels = new List<String>();
        foreach (var item in dic)
        {
            // 已过期，准备删除
            var ci = item.Value;
            if (ci.ExpiredTime <= now)
                toDels.Add(item.Key);
            else
            {
                k++;

                // 超出容量时，所有未过期项都参与 LRU 淘汰，包含永久项。
                if (collectLru)
                {
                    if (!slist.TryGetValue(ci.VisitTime, out var ss))
                        slist.Add(ci.VisitTime, ss = []);

                    ss.Add(item.Key);
                }
            }
        }

        // 如果满了，删除前面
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

            // 从lru列表中删除最先将要过期的数据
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

#pragma warning disable CT0003 // String contains placeholders but is not interpolated
            XTrace.Write(string.Format("[{0}] full, {1:n0}>{2:n0}, deleted [{3:n0}] items", Name, k, Capacity, toDels.Count), LogLevel.Debug);
#pragma warning restore CT0003 // String contains placeholders but is not interpolated
        }

        // 确认删除
        foreach (var item in toDels)
        {
            if (OnExpire(item))
                _cache.TryRemove(item, out _);
        }

        // 修正
        _count = k;
    }

    /// <summary>缓存过期</summary>
    /// <param name="key"></param>
    protected virtual Boolean OnExpire(String key)
    {
        var e = new KeyEventArgs { Key = key, Cancel = false };
        KeyExpired?.Invoke(this, e);

        return !e.Cancel;
    }
    #endregion

    #region 集合
    /// <inheritdoc/>
    public void HashAdd<T>(string key, string hashKey, T value)
    {
        lock (lockThis)
        {
            //获取字典
            var exist = GetDictionary<T>(key);
            if (exist.ContainsKey(hashKey))//如果包含Key
                exist[hashKey] = value;//重新赋值
            else exist.Add(hashKey, value);//加上新的值
            Set(key, exist);
        }
    }

    /// <inheritdoc/>
    public bool HashSet<T>(string key, Dictionary<string, T> dic)
    {
        lock (lockThis)
        {
            //获取字典
            var exist = GetDictionary<T>(key);
            foreach (var it in dic)
            {
                if (exist.ContainsKey(it.Key))//如果包含Key
                    exist[it.Key] = it.Value;//重新赋值
                else exist.Add(it.Key, it.Value);//加上新的值
            }
            return true;
        }
    }

    /// <inheritdoc/>
    public int HashDel<T>(string key, params string[] fields)
    {
        var result = 0;
        //获取字典
        var exist = GetDictionary<T>(key);
        foreach (var field in fields)
        {
            if (field != null && exist.ContainsKey(field))//如果包含Key
            {
                exist.Remove(field);//删除
                result++;
            }
        }
        return result;
    }

    /// <inheritdoc/>
    public List<T> HashGet<T>(string key, params string[] fields)
    {
        var list = new List<T>();
        //获取字典
        var exist = GetDictionary<T>(key);
        foreach (var field in fields)
        {
            if (exist.TryGetValue(field, out var data))//如果包含Key
            {
                list.Add(data);
            }
            else { list.Add(default!); }
        }
        return list;
    }

    /// <inheritdoc/>
    public T HashGetOne<T>(string key, string field)
    {
        //获取字典
        var exist = GetDictionary<T>(key);
        exist.TryGetValue(field, out var result);
        return result!;
    }

    /// <inheritdoc/>
    public IDictionary<string, T> HashGetAll<T>(string key)
    {
        var data = GetDictionary<T>(key);
        return data;
    }
    /// <inheritdoc/>
    public long DelByPattern(string pattern)
    {
        var keys = Keys;//获取所有key
        long count = 0;
        foreach (var item in keys.ToList())
        {
            if (item.StartsWith(pattern))//如果匹配
                count += Remove(item);
        }
        return count;
    }
    #endregion

    #region 属性
    /// <summary>名称</summary>
    public String Name { get; set; }

    /// <summary>默认过期时间。避免Set操作时没有设置过期时间，默认3600秒</summary>
    public Int32 Expire { get; set; } = 3600;

    /// <summary>获取和设置缓存，使用默认过期时间</summary>
    /// <param name="key"></param>
    /// <returns></returns>
    public virtual Object? this[String key] { get => Get<Object>(key); set => Set(key, value); }


    #endregion

    #region 基础操作

    /// <summary>设置缓存项</summary>
    /// <param name="key">键</param>
    /// <param name="value">值</param>
    /// <param name="expire">过期时间</param>
    /// <returns></returns>
    public virtual Boolean Set<T>(String key, T value, TimeSpan expire) => Set(key, value, (Int32)expire.TotalSeconds);

    #endregion

    #region 集合操作
    /// <summary>批量获取缓存项</summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="keys"></param>
    /// <returns></returns>
    public virtual IDictionary<String, T?> GetAll<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)] T>(IEnumerable<String> keys)
    {
        var dic = new Dictionary<String, T?>();
        foreach (var key in keys)
        {
            dic[key] = Get<T>(key);
        }

        return dic;
    }
    #endregion
}
