namespace TUtility;

/// <summary>将异步取消和资源释放的异常转换为操作结果。</summary>
public static class AsyncDisposeHelper
{
    /// <summary>安全地取消令牌源，取消回调异常转换为失败结果。</summary>
    /// <param name="tokenSource">要取消的令牌源。</param>
    /// <returns>取消成功或失败的操作结果。</returns>
    public static async Task<OperResult> SafeCancelAsync(this CancellationTokenSource tokenSource)
    {
        if (tokenSource is null)
        {
            return OperResult.Success;
        }
        try
        {
            await tokenSource.CancelAsync().ConfigureAwait(false);
            return OperResult.Success;
        }
        catch (ObjectDisposedException ex)
        {
            return new OperResult(ex);
        }
        catch (Exception ex)
        {
            return new OperResult(ex);
        }
    }

    /// <summary>安全地异步释放资源，释放异常转换为失败结果。</summary>
    /// <param name="dis">由调用方交付释放的资源。</param>
    /// <returns>释放成功或失败的操作结果。</returns>
    public static async Task<OperResult> SafeDisposeAsync(this IAsyncDisposable dis)
    {
        if (dis == default)
        {
            return OperResult.Success;
        }
        try
        {
            await dis.DisposeAsync().ConfigureAwait(false);
            return OperResult.Success;
        }
        catch (Exception ex)
        {
            return new OperResult(ex);
        }
    }
}
