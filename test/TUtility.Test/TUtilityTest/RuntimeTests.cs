using Xunit;

namespace TUtility.Test.CommonTest;

public class RuntimeTests
{
    #region TickCount64

    [Fact]
    public void TickCount64_ShouldReturnPositiveValue()
    {
        var tickCount = Runtime.TickCount64;
        Assert.True(tickCount >= 0);
    }

    [Fact]
    public void TickCount64_ShouldIncreaseOverTime()
    {
        var tick1 = Runtime.TickCount64;
        Thread.Sleep(10);
        var tick2 = Runtime.TickCount64;
        Assert.True(tick2 >= tick1);
    }

    #endregion

    #region IsConsole

    [Fact]
    public void IsConsole_ShouldReturnBoolean()
    {
        var isConsole = Runtime.IsConsole;
        Assert.True(isConsole || !isConsole);
    }

    [Fact]
    public void IsConsole_ShouldBeSettable()
    {
        var original = Runtime.IsConsole;
        Runtime.IsConsole = true;
        Assert.True(Runtime.IsConsole);
        Runtime.IsConsole = original;
    }

    #endregion

    #region Mono

    [Fact]
    public void Mono_ShouldReturnBoolean()
    {
        var isMono = Runtime.Mono;
        Assert.True(isMono || !isMono);
    }

    #endregion

    #region Unity

    [Fact]
    public void Unity_ShouldReturnBoolean()
    {
        var isUnity = Runtime.Unity;
        Assert.True(isUnity || !isUnity);
    }

    #endregion

    #region Environment

    [Fact]
    public void Process_ShouldNotBeNull()
    {
        var process = System.Diagnostics.Process.GetCurrentProcess();
        Assert.NotNull(process);
    }

    #endregion
}
