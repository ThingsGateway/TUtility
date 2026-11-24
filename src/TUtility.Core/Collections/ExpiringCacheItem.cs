namespace TUtility
{
    /// <summary>缓存项</summary>
    internal sealed class ExpiringCacheItem<TValue>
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
        public ExpiringCacheItem(TValue? value, Int32 expire) => Set(value, expire);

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
}
