using Xunit;

namespace TUtility.Test.CommonTest;

public class WaitLockTests
{
    #region Constructor

    [Fact]
    public void Constructor_Default_ShouldInitialize()
    {
        using var wl = new WaitLock();
        Assert.Equal(1, wl.MaxCount);
        Assert.Equal(1, wl.CurrentCount);
        Assert.False(wl.Waited);
        Assert.False(wl.Waitting);
    }

    [Fact]
    public void Constructor_WithMaxCount_ShouldSetCorrectly()
    {
        using var wl = new WaitLock("TestLock", 3);
        Assert.Equal(3, wl.MaxCount);
        Assert.Equal(3, wl.CurrentCount);
    }

    [Fact]
    public void Constructor_InitialZeroState_ShouldHaveZeroCount()
    {
        using var wl = new WaitLock("TestLock", 1, initialZeroState: true);
        Assert.Equal(0, wl.CurrentCount);
        Assert.True(wl.Waited);
    }

    #endregion

    #region Wait / Release

    [Fact]
    public void Wait_ShouldAcquireLock()
    {
        using var wl = new WaitLock();
        wl.Wait(TestContext.Current.CancellationToken);
        Assert.Equal(0, wl.CurrentCount);
        Assert.True(wl.Waited);
        wl.Release();
        Assert.Equal(1, wl.CurrentCount);
    }

    [Fact]
    public void Wait_WithTimeout_ShouldReturnTrue()
    {
        using var wl = new WaitLock();
        var acquired = wl.Wait(1000, TestContext.Current.CancellationToken);
        Assert.True(acquired);
        wl.Release();
    }

    [Fact]
    public void Wait_WithTimeout_WhenLocked_ShouldReturnFalse()
    {
        using var wl = new WaitLock();
        wl.Wait(TestContext.Current.CancellationToken);
        var acquired = wl.Wait(10, TestContext.Current.CancellationToken);
        Assert.False(acquired);
        wl.Release();
    }

    [Fact]
    public void Release_WhenNotWaited_ShouldNotThrow()
    {
        using var wl = new WaitLock();
        wl.Release();
    }

    [Fact]
    public void Release_FromZeroState_ShouldSignal()
    {
        using var wl = new WaitLock("TestLock", 1, initialZeroState: true);
        Assert.True(wl.Waited);
        wl.Release();
        Assert.False(wl.Waited);
    }

    #endregion

    #region WaitAsync

    [Fact]
    public async Task WaitAsync_ShouldAcquireLock()
    {
        using var wl = new WaitLock();
        await wl.WaitAsync(TestContext.Current.CancellationToken);
        Assert.True(wl.Waited);
        wl.Release();
    }

    [Fact]
    public async Task WaitAsync_WithTimeout_ShouldReturnTrue()
    {
        using var wl = new WaitLock();
        var result = await wl.WaitAsync(1000, TestContext.Current.CancellationToken);
        Assert.True(result);
        wl.Release();
    }

    [Fact]
    public async Task WaitAsync_WithTimeout_WhenLocked_ShouldReturnFalse()
    {
        using var wl = new WaitLock();
        await wl.WaitAsync(TestContext.Current.CancellationToken);
        var result = await wl.WaitAsync(10, TestContext.Current.CancellationToken);
        Assert.False(result);
        wl.Release();
    }

    #endregion

    #region Waitting Property

    [Fact]
    public void Waitting_WhenPartiallyUsed_ShouldBeTrue()
    {
        using var wl = new WaitLock("TestLock", 2);
        Assert.False(wl.Waitting);
        wl.Wait(TestContext.Current.CancellationToken);
        Assert.True(wl.Waitting);
        wl.Release();
    }

    #endregion

    #region Dispose

    [Fact]
    public void Dispose_ShouldMakeReleaseNoOp()
    {
        var wl = new WaitLock();
        wl.Wait(TestContext.Current.CancellationToken);
        wl.Dispose();
        wl.Release(); // Should not throw after dispose
    }

    #endregion
}
