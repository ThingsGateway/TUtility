

namespace TUtility;

/// <summary>
/// 缓存同一输入代次的组合取消源；调用方只借用令牌，源的取消与释放由缓存所有者负责。
/// </summary>
public class LinkedCancellationTokenSourceCache : IDisposable
{
    private CancellationTokenSource? _cachedCts;
    private CancellationToken _token1;
    private CancellationToken _token2;
    private CancellationToken _token3;
    /// <summary>释放后不再创建链接，避免所有者退场后重新登记输入回调。</summary>
    private bool _disposed;

    /// <summary>锁对象</summary>
    protected object lockThis = new();

    /// <summary>
    /// 输入身份完全相同且源未取消时复用，否则释放旧源并建立新链接。
    /// </summary>
    /// <remarks>相同输入允许重叠借用；更换输入前须结束或取消旧代次，最终释放前须等待借用结束。</remarks>
    public CancellationToken GetLinkedToken(CancellationToken token1, CancellationToken token2, CancellationToken token3 = default)
    {
        lock (lockThis)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_cachedCts?.IsCancellationRequested != false ||
                !_token1.Equals(token1) || !_token2.Equals(token2) || !_token3.Equals(token3))
            {
                _cachedCts?.Dispose();
                _cachedCts = CancellationTokenSource.CreateLinkedTokenSource(token1, token2, token3);


                _token1 = token1;
                _token2 = token2;
                _token3 = token3;
            }

            return _cachedCts.Token;
        }
    }

    /// <summary>
    /// 释放资源。
    /// </summary>
    public void Dispose()
    {
        lock (lockThis)
        {
            _disposed = true;
            _cachedCts?.Dispose();
            _cachedCts = null;
        }
        GC.SuppressFinalize(this);
    }
}


