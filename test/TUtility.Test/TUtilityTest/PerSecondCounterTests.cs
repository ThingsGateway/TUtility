using Xunit;

namespace TUtility.Test.CommonTest;

public class PerSecondCounterTests
{
    #region Constructor

    [Fact]
    public void Constructor_DefaultWindowSize_ShouldCreate()
    {
        var counter = new PerSecondCounter();
        Assert.Equal(0, counter.LastSecondCount);
        Assert.Equal(0, counter.MaxPerSecondCount);
    }

    [Fact]
    public void Constructor_CustomWindowSize_ShouldCreate()
    {
        var counter = new PerSecondCounter(10);
        Assert.Equal(0, counter.LastSecondCount);
    }

    [Fact]
    public void Constructor_ZeroWindowSize_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PerSecondCounter(0));
    }

    [Fact]
    public void Constructor_NegativeWindowSize_ShouldThrow()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PerSecondCounter(-1));
    }

    #endregion

    #region Increment

    [Fact]
    public void Increment_ShouldIncreaseCount()
    {
        var counter = new PerSecondCounter();
        counter.Increment();
        Assert.Equal(1, counter.LastSecondCount);
    }

    [Fact]
    public void Increment_MultipleTimes_ShouldIncreaseCount()
    {
        var counter = new PerSecondCounter();
        for (int i = 0; i < 10; i++)
        {
            counter.Increment();
        }
        Assert.Equal(10, counter.LastSecondCount);
    }

    #endregion

    #region MaxPerSecondCount

    [Fact]
    public void MaxPerSecondCount_ShouldTrackMaximum()
    {
        var counter = new PerSecondCounter();
        
        for (int i = 0; i < 5; i++)
        {
            counter.Increment();
        }
        
        Assert.Equal(5, counter.MaxPerSecondCount);
    }

    #endregion

    #region GetTotalCount

    [Fact]
    public void GetTotalCount_Empty_ShouldReturnZero()
    {
        var counter = new PerSecondCounter();
        Assert.Equal(0, counter.GetTotalCount());
    }

    [Fact]
    public void GetTotalCount_AfterIncrements_ShouldReturnCorrectValue()
    {
        var counter = new PerSecondCounter();
        
        for (int i = 0; i < 10; i++)
        {
            counter.Increment();
        }
        
        Assert.Equal(10, counter.GetTotalCount());
    }

    #endregion

    #region Thread Safety

    [Fact]
    public async Task Increment_Concurrent_ShouldBeThreadSafe()
    {
        var counter = new PerSecondCounter();
        var tasks = Enumerable.Range(0, 100)
            .Select(_ => Task.Run(() => counter.Increment()))
            .ToArray();
        
        await Task.WhenAll(tasks);
        
        Assert.Equal(100, counter.LastSecondCount);
        Assert.Equal(100, counter.GetTotalCount());
    }

    [Fact]
    public async Task MaxPerSecondCount_Concurrent_ShouldBeThreadSafe()
    {
        var counter = new PerSecondCounter();
        var tasks = Enumerable.Range(0, 100)
            .Select(_ => Task.Run(() =>
            {
                for (int i = 0; i < 10; i++)
                {
                    counter.Increment();
                }
            }))
            .ToArray();
        
        await Task.WhenAll(tasks);
        
        Assert.Equal(1000, counter.LastSecondCount);
        Assert.Equal(1000, counter.MaxPerSecondCount);
    }

    #endregion
}
