namespace TUtility;

/// <summary>
/// 具有安全销毁功能的可释放对象
/// </summary>
public abstract class SafetyDestructionDisposableObject : IDisposable, IDisposableValue
{
    /// <summary>以原子状态保证并发释放只执行一次。</summary>
    private int _disposed;

    /// <summary>是否已开始释放资源。</summary>
    public bool DisposedValue => Volatile.Read(ref _disposed) != 0;

    /// <summary>释放资源，并取消后续终结处理。</summary>
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try
        {
            SafetyDispose(true);
        }
        finally
        {
            GC.SuppressFinalize(this);
        }
    }

    /// <summary>由派生类型释放资源，每个实例最多调用一次。</summary>
    /// <param name="disposing">是否由释放入口触发。</param>
    protected abstract void SafetyDispose(bool disposing);

    /// <summary>阻止已释放实例继续执行需要资源的操作。</summary>
    protected void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(DisposedValue, this);

    /// <summary>
    /// 析构函数
    /// </summary>
    ~SafetyDestructionDisposableObject()
    {
        this.SafeDispose();
    }
}
