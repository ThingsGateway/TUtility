

namespace TUtility;

/// <inheritdoc/>
public static class OperResultUtil
{
    /// <summary>
    /// 等待读取到指定值，超时返回错误
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="func">执行回调</param>
    /// <param name="value">比较值</param>
    /// <param name="timeout">超时时间</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns></returns>
    public static async ValueTask<OperResult> WaitAsync<T>(Func<CancellationToken, ValueTask<OperResult<T>>> func, T value, int timeout, CancellationToken cancellationToken = default) where T : IEquatable<T>
    {
        using var timeoutToken = new CancellationTokenSource(TimeSpan.FromMilliseconds(timeout));
        using CancellationTokenSource stoppingToken = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutToken.Token);

        while (!stoppingToken.IsCancellationRequested)
        {
            var result = await func(stoppingToken.Token).ConfigureAwait(false);
            if (result.IsSuccess)
            {
                if (result.Content?.Equals(value) == true)
                {
                    return OperResult.Success;
                }
            }
            else
            {
                return result;
            }
        }
        return OperResult.Timeout;
    }
}
