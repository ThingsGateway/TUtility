

namespace TUtility;

/// <summary>
/// 缓存同一输入代次的组合取消源；调用方只借用令牌，源的取消与释放由缓存所有者负责。
/// </summary>
public class LinkedCancellationTokenSourceCache : IDisposable
{
    /// <summary>保留最近一组输入；被替换且仍有租用者的条目由最后一个租用者释放。</summary>
    private LinkedCancellationTokenEntry? _cached;
    /// <summary>释放后不再创建链接，避免所有者退场后重新登记输入回调。</summary>
    private bool _disposed;

    /// <summary>锁对象</summary>
    protected object lockThis = new();

    /// <summary>
    /// 输入身份完全相同且源未取消时复用，否则建立新链接，旧源在全部租约归还后释放。
    /// </summary>
    /// <remarks>相同输入允许重叠借用；更换输入前须结束或取消旧代次，最终释放前须等待借用结束。</remarks>
    public CancellationToken GetLinkedToken(CancellationToken token1, CancellationToken token2, CancellationToken token3 = default)
    {
        CancellationToken token;
        CancellationTokenSource? retired;
        lock (lockThis)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            token = GetEntry(token1, token2, token3, out retired).Source.Token;
        }
        retired?.Dispose();
        return token;
    }

    /// <summary>租用组合令牌；相同输入或已有组合与其原输入的嵌套使用复用有效源，不同并发输入保持各自取消关联。</summary>
    /// <remarks>租约按当前操作使用一次并释放，不复制后重复归还。缓存最多保留一个空闲链接。</remarks>
    public LinkedCancellationTokenLease RentLinkedToken(CancellationToken token1, CancellationToken token2)
    {
        LinkedCancellationTokenLease lease;
        CancellationTokenSource? retired;
        lock (lockThis)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!token1.CanBeCanceled || token1 == token2)
                return new LinkedCancellationTokenLease(token2);
            if (!token2.CanBeCanceled)
                return new LinkedCancellationTokenLease(token1);
            var entry = _cached;
            if (entry is not null && !entry.Source.IsCancellationRequested &&
                (token1 == entry.Source.Token && (token2 == entry.Token1 || token2 == entry.Token2 || token2 == entry.Token3) ||
                 token2 == entry.Source.Token && (token1 == entry.Token1 || token1 == entry.Token2 || token1 == entry.Token3)))
                retired = null;
            else
                entry = GetEntry(token1, token2, default, out retired);
            entry.Borrowers++;
            lease = new LinkedCancellationTokenLease(this, entry);
        }
        retired?.Dispose();
        return lease;
    }

    /// <summary>锁内选择最近一组有效输入；已结束租用的旧源交给调用方在锁外解除注册，避免等待回调时阻塞缓存。</summary>
    private LinkedCancellationTokenEntry GetEntry(CancellationToken token1, CancellationToken token2, CancellationToken token3, out CancellationTokenSource? retired)
    {
        retired = null;
        if (_cached is { } current && !current.Source.IsCancellationRequested &&
            current.Token1 == token1 && current.Token2 == token2 && current.Token3 == token3)
            return current;
        var next = new LinkedCancellationTokenEntry
        {
            Source = token3.CanBeCanceled
                ? CancellationTokenSource.CreateLinkedTokenSource(token1, token2, token3)
                : CancellationTokenSource.CreateLinkedTokenSource(token1, token2),
            Token1 = token1,
            Token2 = token2,
            Token3 = token3
        };
        var previous = _cached;
        _cached = next;
        if (previous is { Borrowers: 0 })
            retired = previous.Source;
        return next;
    }

    /// <summary>归还一次租用；已被缓存替换的链接在最后一个使用者退出后解除输入注册。</summary>
    internal void Return(LinkedCancellationTokenEntry entry)
    {
        CancellationTokenSource? retired = null;
        lock (lockThis)
        {
            if (entry.Borrowers == 0)
                return;
            entry.Borrowers--;
            if (entry.Borrowers == 0 && !ReferenceEquals(entry, _cached))
                retired = entry.Source;
        }
        retired?.Dispose();
    }

    /// <summary>
    /// 释放资源。
    /// </summary>
    public void Dispose()
    {
        CancellationTokenSource? retired = null;
        lock (lockThis)
        {
            _disposed = true;
            var current = _cached;
            _cached = null;
            if (current is { Borrowers: 0 })
                retired = current.Source;
        }
        retired?.Dispose();
        GC.SuppressFinalize(this);
    }
}


