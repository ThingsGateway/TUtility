using TouchSocket.Core;

namespace TUtility;

/// <summary>
/// 当前请求的值类型租约；副本保留租期编号，底层等待对象复用后旧租约不能操作新请求。
/// </summary>
/// <typeparam name="T">响应数据类型。</typeparam>
public readonly struct AsyncWaitLease<T> : IDisposable, IEquatable<AsyncWaitLease<T>>
{
    /// <summary>租约引用的池化等待源，默认租约不占用资源。</summary>
    private readonly AsyncWaitDataSource<T>? _source;

    /// <summary>独立于协议签名和任务源短版本号的租期编号。</summary>
    private readonly long _generation;

    /// <summary>捕获本次租期，后续复制租约不会丢失请求身份。</summary>
    internal AsyncWaitLease(AsyncWaitDataSource<T> source, long generation, int sign)
    {
        _source = source;
        _generation = generation;
        Sign = sign;
    }

    /// <summary>获取尚未转移的响应；已释放或过期的租约返回空。</summary>
    public T? CompletedData => _source is null ? default : _source.GetCompletedData(_generation, false);

    /// <summary>获取当前租期关联的原始数据。</summary>
    public T? PendingData => _source is null ? default : _source.GetPendingData(_generation);

    /// <summary>当前请求的协议签名，不随后续租期改变。</summary>
    public int Sign { get; }

    /// <summary>获取当前请求状态，旧租约不能读取下一次请求的状态。</summary>
    public WaitDataStatus Status => _source?.GetStatus(_generation) ?? WaitDataStatus.Disposed;

    /// <summary>响应已经成功到达。</summary>
    [MemberNotNullWhen(true, nameof(CompletedData))]
    public bool Success => Status == WaitDataStatus.Success;

    /// <summary>只取消当前租期，旧取消操作不能跨请求生效。</summary>
    public void Cancel() => Set(WaitDataStatus.Canceled, default!);

    /// <summary>到期快照携带完整租约，旧回调不能影响复用后的等待源。</summary>
    internal void Timeout() => Set(WaitDataStatus.Overtime, default!);

    /// <summary>尝试接管响应；返回假时响应仍归调用方所有。</summary>
    public bool Set(T result) => Set(WaitDataStatus.Success, result);

    /// <summary>同时核对租期和完成状态，只允许一个完成者接管响应。</summary>
    public bool Set(WaitDataStatus status, T result) => _source?.Set(_generation, status, result) == true;

    /// <summary>将响应所有权交给调用方，租约释放时不再清理已转交的响应。</summary>
    public T? TakeCompletedData() => _source is null ? default : _source.GetCompletedData(_generation, true);

    /// <summary>每个租期只允许等待一次，返回的任务必须消费后才能复用底层等待源。</summary>
    public ValueTask<WaitDataStatus> WaitAsync(CancellationToken token1, CancellationToken token2, CancellationToken token3 = default)
        => (_source ?? throw new ObjectDisposedException(nameof(AsyncWaitLease<T>))).WaitAsync(_generation, token1, token2, token3);

    /// <summary>等待响应，取消和超时分别返回 <see cref="WaitDataStatus.Canceled"/> 和 <see cref="WaitDataStatus.Overtime"/>。</summary>
    /// <remarks>与 <see cref="WaitAsync"/> 共用一次等待机会，返回的任务只可消费一次。仅成功后调用 <see cref="TakeCompletedData"/> 接管响应。</remarks>
    public ValueTask<WaitDataStatus> WaitStatusAsync(CancellationToken token1 = default, CancellationToken token2 = default, CancellationToken token3 = default)
        => (_source ?? throw new ObjectDisposedException(nameof(AsyncWaitLease<T>))).WaitAsync(_generation, token1, token2, token3, true);

    /// <summary>释放当前租期；重复释放或释放旧租约不会将同一等待源重复入池。</summary>
    public void Dispose() => _source?.Dispose(_generation);

    /// <summary>按源和租期比较，签名相同的不同请求仍可区分。</summary>
    public bool Equals(AsyncWaitLease<T> other) => ReferenceEquals(_source, other._source) && _generation == other._generation;

    /// <summary>仅同一等待源的同一租期代表同一请求。</summary>
    public override bool Equals(object? obj) => obj is AsyncWaitLease<T> other && Equals(other);

    /// <summary>将等待源身份和租期共同计入哈希。</summary>
    public override int GetHashCode() => HashCode.Combine(_source, _generation);
}