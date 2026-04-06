using Xunit;

namespace TUtility.Test.CommonTest;

public class PagedListTests
{
    #region Constructor

    [Fact]
    public void Constructor_ShouldInitializeWithDefaults()
    {
        var page = new PagedList<int>();
        Assert.Equal(0, page.Current);
        Assert.Equal(0, page.Total);
        Assert.Equal(0, page.Size);
        Assert.Equal(0, page.Pages);
        Assert.False(page.HasNextPages);
        Assert.False(page.HasPrevPages);
    }

    #endregion

    #region Properties

    [Fact]
    public void Records_ShouldBeSettable()
    {
        var page = new PagedList<string>();
        var records = new List<string> { "a", "b", "c" };
        page.Records = records;
        
        Assert.Equal(3, page.Records.Count);
        Assert.Equal("a", page.Records[0]);
    }

    [Fact]
    public void Current_ShouldBeSettable()
    {
        var page = new PagedList<int> { Current = 5 };
        Assert.Equal(5, page.Current);
    }

    [Fact]
    public void Total_ShouldBeSettable()
    {
        var page = new PagedList<int> { Total = 100 };
        Assert.Equal(100, page.Total);
    }

    [Fact]
    public void Size_ShouldBeSettable()
    {
        var page = new PagedList<int> { Size = 10 };
        Assert.Equal(10, page.Size);
    }

    [Fact]
    public void Pages_ShouldBeSettable()
    {
        var page = new PagedList<int> { Pages = 10 };
        Assert.Equal(10, page.Pages);
    }

    [Fact]
    public void HasNextPages_ShouldBeSettable()
    {
        var page = new PagedList<int> { HasNextPages = true };
        Assert.True(page.HasNextPages);
    }

    [Fact]
    public void HasPrevPages_ShouldBeSettable()
    {
        var page = new PagedList<int> { HasPrevPages = true };
        Assert.True(page.HasPrevPages);
    }

    #endregion

    #region Typical Usage

    [Fact]
    public void PagedList_TypicalFirstPage_ShouldHaveCorrectProperties()
    {
        var page = new PagedList<int>
        {
            Current = 1,
            Size = 10,
            Total = 95,
            Pages = 10,
            HasNextPages = true,
            HasPrevPages = false,
            Records = Enumerable.Range(1, 10).ToList()
        };
        
        Assert.Equal(1, page.Current);
        Assert.Equal(10, page.Size);
        Assert.Equal(95, page.Total);
        Assert.Equal(10, page.Pages);
        Assert.True(page.HasNextPages);
        Assert.False(page.HasPrevPages);
        Assert.Equal(10, page.Records.Count);
    }

    [Fact]
    public void PagedList_MiddlePage_ShouldHaveBothNavigation()
    {
        var page = new PagedList<int>
        {
            Current = 5,
            Size = 10,
            Total = 100,
            Pages = 10,
            HasNextPages = true,
            HasPrevPages = true,
            Records = Enumerable.Range(41, 10).ToList()
        };
        
        Assert.True(page.HasNextPages);
        Assert.True(page.HasPrevPages);
    }

    [Fact]
    public void PagedList_LastPage_ShouldHavePrevOnly()
    {
        var page = new PagedList<int>
        {
            Current = 10,
            Size = 10,
            Total = 100,
            Pages = 10,
            HasNextPages = false,
            HasPrevPages = true,
            Records = Enumerable.Range(91, 10).ToList()
        };
        
        Assert.False(page.HasNextPages);
        Assert.True(page.HasPrevPages);
    }

    #endregion
}
