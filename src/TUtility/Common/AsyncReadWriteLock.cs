//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using TouchSocket.Core;

using TUtility.PooledAwait;


namespace TUtility;

/// <summary>
/// 异步读写锁。支持多个线程并发读取，但写入时会阻止所有读取。
/// </summary>
public class AsyncReadWriteLock : IDisposable
{
    private readonly int _writeReadRatio = 3; // 写3次会允许1次读，但写入也不会被阻止，具体协议取决于插件协议实现

    /// <summary>
    /// 初始化异步读写锁。
    /// </summary>
    /// <param name="writeReadRatio">写读比率。</param>
    /// <param name="writePriority">是否优先写入。</param>
    public AsyncReadWriteLock(int writeReadRatio, bool writePriority)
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
    /// 获取读锁，支持多个线程并发读取，但写入时会阻止所有读取。
    /// </summary>
    public ValueTask<CancellationToken> ReaderLockAsync(CancellationToken cancellationToken)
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
            AsyncReadWriteLock @this,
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
    /// <summary>是否有等待的写操作</summary>
    public bool WriteWaited => _writerCount > 0;
    /// <summary>是否有等待的读操作</summary>
    public bool ReadWaited => _readerCount > 0;

    /// <summary>
    /// 获取写锁，阻止所有读取。
    /// </summary>
    public ValueTask<IDisposable> WriterLockAsync()
    {
        return WriterLockAsync(this);

        static async PooledValueTask<IDisposable> WriterLockAsync(AsyncReadWriteLock @this)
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

    /// <summary>
    /// 获取可响应取消的写锁；取消发生在锁交接前或刚取得锁时都会释放本次写锁。
    /// </summary>
    /// <param name="cancellationToken">等待或进入写锁期间的取消令牌。</param>
    /// <returns>已取得的写锁。</returns>
    public async ValueTask<IDisposable> WriterLockAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var writer = await WriterLockAsync().ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            return writer;
        }
        catch
        {
            writer.Dispose();
            throw;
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
        private readonly AsyncReadWriteLock _lock;

        public Writer(AsyncReadWriteLock lockObj)
        {
            _lock = lockObj;
        }

        public void Dispose()
        {
            _lock?.ReleaseWriter();
        }
    }
}
