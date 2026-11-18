using Xunit;

namespace TUtility.Test.CommonTest;

public class WritePriorityReadCoordinatorTests
{
    #region Constructor

    [Fact]
    public void Constructor_ShouldInitializeCorrectly()
    {
        var rwLock = new WritePriorityReadCoordinator(3, true);
        Assert.False(rwLock.HasActiveWriters);
        Assert.False(rwLock.HasWaitingReaders);
    }

    [Fact]
    public void Constructor_WithWritePriorityFalse_ShouldWork()
    {
        var rwLock = new WritePriorityReadCoordinator(3, false);
        Assert.False(rwLock.HasActiveWriters);
    }

    #endregion

    #region WaitForReadAsync

    [Fact]
    public async Task WaitForReadAsync_WhenNoWriter_ShouldReturnImmediately()
    {
        var rwLock = new WritePriorityReadCoordinator(3, true);
        var token = await rwLock.WaitForReadAsync(CancellationToken.None);
        Assert.False(token.IsCancellationRequested);
    }

    [Fact]
    public async Task WaitForReadAsync_MultipleReaders_ShouldAllSucceed()
    {
        var rwLock = new WritePriorityReadCoordinator(3, true);
        var tasks = new List<Task<CancellationToken>>();

        for (int i = 0; i < 5; i++)
        {
            tasks.Add(rwLock.WaitForReadAsync(CancellationToken.None).AsTask());
        }

        var results = await Task.WhenAll(tasks);
        Assert.All(results, token => Assert.False(token.IsCancellationRequested));
    }

    [Fact]
    public async Task WaitForReadAsync_WithCancellationToken_ShouldRespectCancellation()
    {
        var rwLock = new WritePriorityReadCoordinator(3, true);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await rwLock.EnterWriteAsync();
            await rwLock.WaitForReadAsync(cts.Token);
        });
    }

    #endregion

    #region EnterWriteAsync

    [Fact]
    public async Task EnterWriteAsync_ShouldReturnDisposable()
    {
        var rwLock = new WritePriorityReadCoordinator(3, true);
        var writerLock = await rwLock.EnterWriteAsync();
        Assert.NotNull(writerLock);
        Assert.True(rwLock.HasActiveWriters);
        writerLock.Dispose();
    }

    [Fact]
    public async Task EnterWriteAsync_AfterDispose_ShouldReleaseWriter()
    {
        var rwLock = new WritePriorityReadCoordinator(3, true);
        var writerLock = await rwLock.EnterWriteAsync();
        Assert.True(rwLock.HasActiveWriters);
        writerLock.Dispose();
        Assert.False(rwLock.HasActiveWriters);
    }

    /// <summary>多个写资格可同时进入，释放一个资格不代表其余写操作已经退出。</summary>
    [Fact]
    public async Task EnterWriteAsync_MultipleWriters_ShouldEnterWithoutMutualExclusion()
    {
        var rwLock = new WritePriorityReadCoordinator(3, true);
        var writerLock1 = await rwLock.EnterWriteAsync();
        Assert.True(rwLock.HasActiveWriters);

        var writerLock2Task = rwLock.EnterWriteAsync().AsTask();
        Assert.True(rwLock.HasActiveWriters);
        Assert.True(writerLock2Task.IsCompletedSuccessfully);

        writerLock1.Dispose();
        var writerLock2 = await writerLock2Task;
        Assert.True(rwLock.HasActiveWriters);
        writerLock2.Dispose();
    }

    #endregion

    #region Read/Write Interaction

    [Fact]
    public async Task WriterLock_ShouldBlockReaders()
    {
        var rwLock = new WritePriorityReadCoordinator(3, true);
        var writerLock = await rwLock.EnterWriteAsync();

        var readerTask = rwLock.WaitForReadAsync(CancellationToken.None).AsTask();
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.False(readerTask.IsCompleted);
        writerLock.Dispose();

        var token = await readerTask;
        Assert.False(token.IsCancellationRequested);
    }

    [Fact]
    public async Task ReaderLock_AfterWriterRelease_ShouldSucceed()
    {
        var rwLock = new WritePriorityReadCoordinator(3, true);
        var writerLock = await rwLock.EnterWriteAsync();
        writerLock.Dispose();

        var token = await rwLock.WaitForReadAsync(CancellationToken.None);
        Assert.False(token.IsCancellationRequested);
    }

    [Fact]
    public async Task WritePriority_True_ShouldCancelExistingReaders()
    {
        var rwLock = new WritePriorityReadCoordinator(3, writePriority: true);
        var readerToken = await rwLock.WaitForReadAsync(CancellationToken.None);

        var writerLock = await rwLock.EnterWriteAsync();

        Assert.True(readerToken.IsCancellationRequested);
        writerLock.Dispose();
    }

    [Fact]
    public async Task WritePriority_False_ShouldNotCancelExistingReaders()
    {
        var rwLock = new WritePriorityReadCoordinator(3, writePriority: false);
        var readerToken = await rwLock.WaitForReadAsync(CancellationToken.None);

        var writerLock = await rwLock.EnterWriteAsync();

        Assert.False(readerToken.IsCancellationRequested);
        writerLock.Dispose();
    }

    #endregion

    #region WriteReadRatio

    [Fact]
    public async Task WriteReadRatio_ShouldAllowReadAfterMultipleWrites()
    {
        var rwLock = new WritePriorityReadCoordinator(2, true);

        var writer1 = await rwLock.EnterWriteAsync();
        writer1.Dispose();

        var writer2 = await rwLock.EnterWriteAsync();
        writer2.Dispose();

        var writer3 = await rwLock.EnterWriteAsync();
        writer3.Dispose();

        var token = await rwLock.WaitForReadAsync(CancellationToken.None);
        Assert.False(token.IsCancellationRequested);
    }

    #endregion

    #region Dispose

    [Fact]
    public void Dispose_ShouldNotThrow()
    {
        var rwLock = new WritePriorityReadCoordinator(3, true);
        var exception = Record.Exception(() => rwLock.Dispose());
        Assert.Null(exception);
    }

    [Fact]
    public async Task Dispose_ShouldReleaseWaitingReaders()
    {
        var rwLock = new WritePriorityReadCoordinator(3, true);
        var writerLock = await rwLock.EnterWriteAsync();

        var readerTask = rwLock.WaitForReadAsync(CancellationToken.None).AsTask();
        await Task.Delay(50, TestContext.Current.CancellationToken);

        rwLock.Dispose();

        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.True(readerTask.IsCompleted);
    }

    #endregion

    #region Properties

    [Fact]
    public void HasActiveWriters_NoWriter_ShouldReturnFalse()
    {
        var rwLock = new WritePriorityReadCoordinator(3, true);
        Assert.False(rwLock.HasActiveWriters);
    }

    [Fact]
    public async Task HasActiveWriters_WithWriter_ShouldReturnTrue()
    {
        var rwLock = new WritePriorityReadCoordinator(3, true);
        var writerLock = await rwLock.EnterWriteAsync();
        Assert.True(rwLock.HasActiveWriters);
        writerLock.Dispose();
    }

    [Fact]
    public void HasWaitingReaders_NoBlockedReaders_ShouldReturnFalse()
    {
        var rwLock = new WritePriorityReadCoordinator(3, true);
        Assert.False(rwLock.HasWaitingReaders);
    }

    #endregion
}
