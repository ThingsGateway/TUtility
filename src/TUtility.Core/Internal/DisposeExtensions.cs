namespace TUtility.Internal;

/// <summary>为程序集内部的清理路径隔离资源释放异常。</summary>
internal static class DisposeExtensions
{
    /// <summary>取消内部异步操作，忽略令牌源释放和取消回调异常。</summary>
    internal static async ValueTask SafeCancelAsync(this CancellationTokenSource? source)
    {
        try
        {
            if (source is not null) await source.CancelAsync().ConfigureAwait(false);
        }
        catch { }
    }

    /// <summary>取消内部令牌源，忽略已释放或取消回调抛出的异常。</summary>
    internal static void SafeCancel(this CancellationTokenSource? source)
    {
        try { source?.Cancel(); }
        catch { }
    }

    /// <summary>允许空资源和重复清理，释放失败不阻止后续资源清理。</summary>
    internal static void SafeDispose(this IDisposable? resource)
    {
        try { resource?.Dispose(); }
        catch { }
    }
}
