using Xunit;

namespace TUtility.Test.CommonTest;

public class ValueStopwatchTests
{
    #region StartNew / IsActive

    [Fact]
    public void StartNew_ShouldReturnActiveInstance()
    {
        var sw = ValueStopwatch.StartNew();
        Assert.True(sw.IsActive);
    }

    [Fact]
    public void Default_ShouldBeInactive()
    {
        var sw = default(ValueStopwatch);
        Assert.False(sw.IsActive);
    }

    #endregion

    #region GetElapsedTime (instance)

    [Fact]
    public void GetElapsedTime_ShouldReturnNonNegative()
    {
        var sw = ValueStopwatch.StartNew();
        Thread.Sleep(10);
        var elapsed = sw.GetElapsedTime();
        Assert.True(elapsed >= TimeSpan.Zero);
    }

    [Fact]
    public void GetElapsedTime_Default_ShouldThrow()
    {
        var sw = default(ValueStopwatch);
        Assert.Throws<InvalidOperationException>(() => sw.GetElapsedTime());
    }

    [Fact]
    public void GetElapsedTime_ShouldIncreaseOverTime()
    {
        var sw = ValueStopwatch.StartNew();
        Thread.Sleep(50);
        var elapsed1 = sw.GetElapsedTime();
        Thread.Sleep(50);
        var elapsed2 = sw.GetElapsedTime();
        Assert.True(elapsed2 > elapsed1);
    }

    #endregion

    #region GetElapsedTime (static)

    [Fact]
    public void GetElapsedTime_Static_ShouldCalculateTimeDifference()
    {
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        Thread.Sleep(20);
        var end = System.Diagnostics.Stopwatch.GetTimestamp();

        var elapsed = ValueStopwatch.GetElapsedTime(start, end);
        Assert.True(elapsed > TimeSpan.Zero);
        Assert.True(elapsed.TotalMilliseconds >= 10);
    }

    [Fact]
    public void GetElapsedTime_Static_SameTimestamp_ShouldReturnZero()
    {
        var ts = System.Diagnostics.Stopwatch.GetTimestamp();
        var elapsed = ValueStopwatch.GetElapsedTime(ts, ts);
        Assert.Equal(TimeSpan.Zero, elapsed);
    }

    #endregion

    #region Equals / GetHashCode

    [Fact]
    public void Equals_SameTimestamp_ShouldBeEqual()
    {
        var sw1 = ValueStopwatch.StartNew();
        var sw2 = sw1;
        Assert.True(sw1.Equals(sw2));
        Assert.True(sw1.Equals((object)sw2));
    }

    [Fact]
    public void Equals_DifferentTimestamp_ShouldNotBeEqual()
    {
        var sw1 = ValueStopwatch.StartNew();
        Thread.Sleep(1);
        var sw2 = ValueStopwatch.StartNew();
        Assert.False(sw1.Equals(sw2));
    }

    [Fact]
    public void Equals_NonValueStopwatch_ShouldReturnFalse()
    {
        var sw = ValueStopwatch.StartNew();
        Assert.False(sw.Equals("not a stopwatch"));
        Assert.False(sw.Equals(null));
    }

    [Fact]
    public void GetHashCode_SameInstances_ShouldBeEqual()
    {
        var sw1 = ValueStopwatch.StartNew();
        var sw2 = sw1;
        Assert.Equal(sw1.GetHashCode(), sw2.GetHashCode());
    }

    #endregion
}
