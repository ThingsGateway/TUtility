

using TouchSocket.Core;

using TUtility.PooledAwait;


namespace TUtility;

/// <summary>
/// 协调读准入与写优先取消通知；允许多个写者同时取得资格，不提供协议互斥。
/// </summary>
/// <remarks>调用方须组合读令牌并等待协议操作退出；写资格仅控制后续读准入，协议自身负责串行化。</remarks>
public class WritePriorityReadCoordinator : IDisposable
{
    private readonly int _writeReadRatio = 3; // 写3次会允许1次读，但写入也不会被阻止，具体协议取决于插件协议实现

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
    private readonly AsyncAutoResetEvent _readerGate = new AsyncAutoResetEvent(false); // 控制读计数
    private long _writerCount = 0; // 当前活跃的写线程数
    private long _readerCount = 0; // 当前被阻塞的读线程数
    private CancellationTokenSource _cancellationTokenSource = new CancellationTokenSource();
    /// <summary>
    /// 等待读准入并返回取消令牌；不登记活跃读者，也不持有协议资源。
    /// </summary>
    public ValueTask<CancellationToken> WaitForReadAsync(CancellationToken cancellationToken)
    {
        if (Interlocked.Read(ref _writerCount) == 0)
        {
            CancellationToken token;
            lock (lockObject)
            {
                token = _cancellationTokenSource.Token;
            }

            return new(token);
        }

        return SlowPath(this, cancellationToken);

        static async PooledValueTask<CancellationToken> SlowPath(
            WritePriorityReadCoordinator @this,
            CancellationToken cancellationToken)
        {
            Task? task = null;

            lock (@this.lockObject)
            {
                if (Interlocked.Read(ref @this._writerCount) > 0)
                    task = @this._readerGate.WaitOneAsync(cancellationToken);
            }

            if (task != null)
            {
                Interlocked.Increment(ref @this._readerCount);

                try
                {
                    await task.ConfigureAwait(false);
                }
                finally
                {
                    Interlocked.Decrement(ref @this._readerCount);
                }
            }

            CancellationToken token;

            lock (@this.lockObject)
            {
                token = @this._cancellationTokenSource.Token;
            }

            return token;
        }
    }
    /// <summary>是否存在尚未释放的写资格，不能据此推断写者是否在等待或独占资源。</summary>
    public bool HasActiveWriters => _writerCount > 0;
    /// <summary>是否有等待的读操作</summary>
    public bool HasWaitingReaders => _readerCount > 0;

    /// <summary>
    /// 登记写资格，按配置取消先前读令牌；不等待其他写者或读操作退出。
    /// </summary>
    public ValueTask<IDisposable> EnterWriteAsync()
    {
        return EnterWriteAsync(this);

        static async PooledValueTask<IDisposable> EnterWriteAsync(WritePriorityReadCoordinator @this)
        {
            if (Interlocked.Increment(ref @this._writerCount) == 1)
            {
                if (@this._writePriority)
                {
                    CancellationTokenSource? cancellationTokenSource = null;
                    lock (@this.lockObject)
                    {
                        cancellationTokenSource = @this._cancellationTokenSource;
                        @this._cancellationTokenSource = new();
                    }
                    await cancellationTokenSource.SafeCancelAsync().ConfigureAwait(false); // 取消读取
                    cancellationTokenSource.SafeDispose();
                }
            }

            return new Writer(@this);
        }
    }

    private object lockObject = new();
    private void ReleaseWriter()
    {
        var writerCount = Interlocked.Decrement(ref _writerCount);

        lock (lockObject)
        {
            if (writerCount == 0)
            {
                _writeSinceLastReadCount = 0;

                _readerGate.SetAll();
            }
            else
            {


                // 读写占空比， 用于控制写操作与读操作的比率。该比率 n 次写入操作会执行一次读取操作。即使在应用程序执行大量的连续写入操作时，也必须确保足够的读取数据处理时间。相对于更加均衡的读写数据流而言，该特点使得外部写入可连续无顾忌操作
                if (_writeReadRatio > 0)
                {

                    if (++_writeSinceLastReadCount >= _writeReadRatio)
                    {
                        _writeSinceLastReadCount = 0;
                        _readerGate.Set();
                    }
                }
                else
                {
                    _readerGate.Set();
                }
            }

        }
    }

    /// <summary>
    /// 释放资源。
    /// </summary>
    public void Dispose()
    {
        lock (lockObject)
        {
            if (_cancellationTokenSource != null)
            {
                _cancellationTokenSource.SafeCancel();
                _cancellationTokenSource.SafeDispose();
            }
            _readerGate.SetAll();
        }
    }

    private int _writeSinceLastReadCount = 0;
    private struct Writer : IDisposable
    {
        private readonly WritePriorityReadCoordinator _lock;

        public Writer(WritePriorityReadCoordinator lockObj)
        {
            _lock = lockObj;
        }

        public void Dispose()
        {
            _lock?.ReleaseWriter();
        }
    }
}
