namespace TUtility;

/// <summary>
/// 具有释放的对象。内部实现了<see cref="GC.SuppressFinalize(object)"/>，但不包括析构函数相关。
/// </summary>
public abstract partial class SafetyAsyncDisposableObject : AsyncDisposableObject
{
    private int m_disposed = 0;

    /// <inheritdoc/>
    protected sealed override async Task DisposeAsync(bool disposing)
    {
        if (this.DisposedValue)
        {
            return;
        }

        if (Interlocked.Exchange(ref this.m_disposed, 1) == 0)
        {
            await SafetyDisposeAsync(disposing).ConfigureAwait(false);
        }
        await base.DisposeAsync(disposing).ConfigureAwait(false);
    }

    /// <summary>
    /// 线程安全模式的释放，无论是<see cref="IAsyncDisposable"/>还是<see cref="GC"/>执行，都只会触发一次
    /// </summary>
    protected abstract Task SafetyDisposeAsync(bool disposing);
}