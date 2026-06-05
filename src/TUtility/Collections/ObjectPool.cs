using TouchSocket.Core;
namespace TUtility;

/// <summary>
/// 池化，不保留借出的对象
/// </summary>
/// <typeparam name="T"></typeparam>
public class ObjectPool<T> where T : class
{
    #region 属性
    /// <summary>名称</summary>
    public String Name { get; set; }

    /// <summary>空闲个数</summary>
    public Int32 FreeCount => _free.Count;


    /// <summary>基础空闲集合。只保存最小个数，最热部分</summary>
    private readonly Stack<T> _free = new();

    #endregion

    #region 构造
    /// <summary>实例化一个资源池</summary>
    public ObjectPool()
    {
        Name = $"ObjectPool<{typeof(T).Name}>";
    }

    /// <summary>
    /// 实例化一个资源池。
    /// </summary>
    /// <param name="useGcClear">是否使用 GC 清理回调。</param>
    public ObjectPool(Boolean useGcClear) : this()
    {
        if (useGcClear) Gen2GcCallback.Register(s => (s as ObjectPool<T>)!.OnGen2(), this);
    }
    private Int64 _next;
    private Boolean OnGen2()
    {
        var now = Runtime.TickCount64;
        if (_next <= 0)
            _next = now + 300000;
        else if (_next < now)
        {
            Clear();
            _next = now + 300000;
        }

        return true;
    }


    #endregion

    #region 主方法
    /// <summary>借出</summary>
    /// <returns></returns>
    public virtual T? TryGet()
    {
        T? pi = null;
        {
            lock (lockThis)
            {
                if (_free.Count > 0)
                {
                    pi = _free.Pop();
                    if (!OnGet(pi)) return null;
                }
                else
                {
                    pi = null;
                }
            }

            // 如果拿到的对象不可用，则重新借
        }

        return pi;
    }

    /// <summary>借出时是否可用</summary>
    /// <param name="value"></param>
    /// <returns></returns>
    protected virtual Boolean OnGet(T value) => true;

    /// <summary>归还</summary>
    /// <param name="value"></param>
    public virtual Boolean TryPut(T value)
    {
        if (value == null) return false;

        // 是否可用
        if (!OnReturn(value))
        {
            return false;
        }
        if ((value is IDisposableObject db && db.DisposedValue) || (value is IDisposableValue db2 && db2.DisposedValue))
        {
            return false;
        }
        lock (lockThis)
        {
            _free.Push(value);
        }

        return true;
    }

    /// <summary>归还时是否可用</summary>
    /// <param name="value"></param>
    /// <returns></returns>
    protected virtual Boolean OnReturn(T value) => true;

    /// <summary>清空已有对象</summary>
    public virtual Int32 Clear()
    {
        lock (lockThis)
        {
            var count = _free.Count;
            while (_free.Count > 0)
            {
                var pi = _free.Pop();
            }

            return count;
        }

    }

    #endregion

    /// <summary>锁对象</summary>
    protected object lockThis = new();
}
