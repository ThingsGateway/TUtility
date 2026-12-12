namespace TUtility;

/// <summary>当前操作对缓存链接的一次借用；使用结束后释放，不复制后重复归还。</summary>
public readonly struct LinkedCancellationTokenLease : IDisposable
{
    /// <summary>拥有链接与租用计数的缓存；直接借用单个输入时为空。</summary>
    private readonly LinkedCancellationTokenSourceCache? _owner;

    /// <summary>保持本次输入的取消注册，直到操作归还租约。</summary>
    private readonly LinkedCancellationTokenEntry? _entry;

    /// <summary>直接借用单个有效输入，不创建组合源或接管输入源的释放责任。</summary>
    internal LinkedCancellationTokenLease(CancellationToken token) => Token = token;

    /// <summary>记录缓存中本次已经登记租用的链接，结构本身不分配托管对象。</summary>
    internal LinkedCancellationTokenLease(LinkedCancellationTokenSourceCache owner, LinkedCancellationTokenEntry entry)
    {
        _owner = owner;
        _entry = entry;
        Token = entry.Source.Token;
    }

    /// <summary>供本次连接、排队及收发使用的组合取消令牌。</summary>
    public CancellationToken Token { get; }

    /// <summary>归还本次租用，缓存继续保留最近一组可复用输入。</summary>
    public void Dispose()
    {
        if (_entry != null)
            _owner!.Return(_entry);
    }
}
