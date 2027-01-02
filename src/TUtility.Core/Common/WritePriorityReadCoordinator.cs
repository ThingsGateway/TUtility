

using TUtility.PooledAwait;


namespace TUtility;

/// <summary>
/// 协调读准入与写优先取消通知；允许多个写者同时取得资格，不提供协议互斥。
/// </summary>
/// <remarks>调用方须组合读令牌并等待协议操作退出；写资格仅控制后续读准入，协议自身负责串行化。</remarks>
public class WritePriorityReadCoordinator : IDisposable
{
    /// <summary>读准入、写者计数和当前读令牌随同一把锁切换。</summary>
    private readonly object _syncRoot = new();
    /// <summary>连续写入期间，每释放指定次数的写资格就允许一次读取。</summary>
    private readonly int _writeReadRatio;

    /// <summary>
    /// 配置写读比例和读取消策略；写资格不提供写者之间的互斥。
    /// </summary>
    /// <param name="writeReadRatio">写读比率。</param>
    /// <param name="writePriority">是否优先写入。</param>
    public WritePriorityReadCoordinator(int writeReadRatio, bool writePriority)
    {
        _writeReadRatio = writeReadRatio;
        _writePriority = writePriority;
    }

    private readonly bool _writePriority;
    private readonly AsyncAutoResetEvent _readerGate = new(false);
    private int _writerCount;
    private int _readerCount;
    private int _writeSinceLastReadCount;
    /// <summary>当前批次的读令牌源，置空表示已关闭准入。</summary>
    private CancellationTokenSource? _cancellationTokenSource = new();

    /// <summary>读取准入状态时一并取得对应的令牌，排队的读者也沿用这一批的令牌。</summary>
    public ValueTask<CancellationToken> WaitForReadAsync(CancellationToken cancellationToken)
    {
        Task pending;
        CancellationToken readToken;
        lock (_syncRoot)
        {
            ObjectDisposedException.ThrowIf(_cancellationTokenSource == null, this);
            readToken = _cancellationTokenSource.Token;
            if (_writerCount == 0) return new(readToken);
            pending = _readerGate.WaitOneAsync(cancellationToken);
        }

        return WaitForAdmissionAsync(this, pending, readToken);

        // 放行与取消都结束本次等待，后续写入不能替换已经交给读者的令牌。
        static async PooledValueTask<CancellationToken> WaitForAdmissionAsync(
            WritePriorityReadCoordinator owner, Task pending, CancellationToken readToken)
        {
            Interlocked.Increment(ref owner._readerCount);
            try
            {
                await pending.ConfigureAwait(false);
                return readToken;
            }
            finally
            {
                Interlocked.Decrement(ref owner._readerCount);
            }
        }
    }

    /// <summary>是否存在尚未释放的写资格，不能据此推断写者是否在等待或独占资源。</summary>
    public bool HasActiveWriters => Volatile.Read(ref _writerCount) > 0;
    /// <summary>是否有等待的读操作</summary>
    public bool HasWaitingReaders => Volatile.Read(ref _readerCount) > 0;

    /// <summary>
    /// 登记写资格，按配置取消先前读令牌；不等待其他写者或读操作退出。
    /// </summary>
    public ValueTask<IDisposable> EnterWriteAsync()
    {
        CancellationTokenSource previous;
        lock (_syncRoot)
        {
            ObjectDisposedException.ThrowIf(_cancellationTokenSource == null, this);
            if (++_writerCount != 1 || !_writePriority) return new(new Writer(this));

            previous = _cancellationTokenSource;
            _cancellationTokenSource = new();
        }
        return CancelPreviousReadsAsync(this, previous);

        // 取消可能执行协议回调，放在准入锁外等待。
        static async PooledValueTask<IDisposable> CancelPreviousReadsAsync(
            WritePriorityReadCoordinator owner, CancellationTokenSource previous)
        {
            await previous.SafeCancelAsync().ConfigureAwait(false);
            previous.SafeDispose();
            return new Writer(owner);
        }
    }

    /// <summary>最后一个写者放行全部读者，连续写入时按配置放行单个读者。</summary>
    private void ReleaseWriter()
    {
        lock (_syncRoot)
        {
            if (--_writerCount == 0)
            {
                _writeSinceLastReadCount = 0;
                _readerGate.SetAll();
            }
            else if (_writeReadRatio <= 0 || ++_writeSinceLastReadCount >= _writeReadRatio)
            {
                _writeSinceLastReadCount = 0;
                // 本次机会只给正在排队的读者，不能越过下一轮写入。
                _readerGate.Set(retainSignal: false);
            }
        }
    }

    /// <summary>停止新的读写准入，在锁外取消当前读取并唤醒已排队的读者。</summary>
    public void Dispose()
    {
        CancellationTokenSource source;
        lock (_syncRoot)
        {
            if (_cancellationTokenSource == null) return;
            source = _cancellationTokenSource;
            _cancellationTokenSource = null;
        }
        source.SafeCancel();
        source.SafeDispose();
        _readerGate.SetAll();
    }

    /// <summary>每次进入只归还一次写资格，避免重复释放提前放行读者。</summary>
    private struct Writer : IDisposable
    {
        /// <summary>归还资格时清空所属协调器。</summary>
        private WritePriorityReadCoordinator? _owner;

        /// <summary>记录取得本次写资格的协调器。</summary>
        public Writer(WritePriorityReadCoordinator owner) => _owner = owner;

        /// <summary>首次释放更新写者计数。</summary>
        public void Dispose() => Interlocked.Exchange(ref _owner, null)?.ReleaseWriter();
    }
}
