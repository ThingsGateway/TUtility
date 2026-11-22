using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>验证延迟序列分页只保留当前页，精确计数、显式计数和排序投影遵守同一分页合同。</summary>
public sealed class EnumerablePagingTests
{
    /// <summary>筛选计数与当前页收集共用一次遍历，避免重复执行有状态或昂贵的筛选。</summary>
    [Fact]
    public void FilteredSource_CountsAndCollectsPageInOneEnumeration()
    {
        var visited = 0;
        var source = Enumerable.Range(1, 101).Where(value => { visited++; return value % 3 == 0; });
        var page = source.ToPagedList(new BasePageInput { Current = 3, Size = 10 });

        Assert.Equal(101, visited);
        Assert.Equal(33, page.Total);
        Assert.Equal(4, page.Pages);
        Assert.Equal(Enumerable.Range(21, 10).Select(value => value * 3), page.Records);
        Assert.True(page.HasNextPages);
        Assert.True(page.HasPrevPages);
    }

    /// <summary>十万候选的默认分页不应分配容纳完整筛选结果的数组。</summary>
    [Fact]
    public void FilteredPage_AllocatesOnlyForCurrentPage()
    {
        var source = Enumerable.Range(1, 100_000).Where(static value => value % 2 == 0);
        var input = new BasePageInput { Current = 2, Size = 50 };
#pragma warning disable CA1851 // “IEnumerable”集合可能的多个枚举
        for (var index = 0; index < 3; index++) source.ToPagedList(input);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var page = source.ToPagedList(input);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
#pragma warning restore CA1851 // “IEnumerable”集合可能的多个枚举

        Assert.Equal(50_000, page.Total);
        Assert.Equal(Enumerable.Range(51, 50).Select(value => value * 2), page.Records);
        Assert.True(allocated < 16_384, $"Page allocated {allocated} bytes.");
    }

    /// <summary>调用方已提供准确计数时，只读取抵达当前页所需的数据。</summary>
    [Fact]
    public void SuppliedCount_StopsAfterCurrentPage()
    {
        var visited = 0;
        var source = Enumerable.Range(1, 100_000).Where(value => { visited++; return true; });
        var page = source.ToPagedList(new BasePageInput { Current = 4, Size = 10 }, 100_000);

        Assert.Equal(40, visited);
        Assert.Equal(100_000, page.Total);
        Assert.Equal(Enumerable.Range(31, 10), page.Records);
    }

    /// <summary>已知总数的越界页无需读取源数据，也不能因偏移溢出返回第一页。</summary>
    [Fact]
    public void SuppliedCount_OutOfRangePageDoesNotReadSource()
    {
        var visited = 0;
        var source = Enumerable.Range(1, 10).Where(value => { visited++; return true; });
        var page = source.ToPagedList(new BasePageInput { Current = int.MaxValue, Size = int.MaxValue }, 10);

        Assert.Equal(0, visited);
        Assert.Equal(10, page.Total);
        Assert.Empty(page.Records);
        Assert.Equal(1, page.Pages);
    }

    /// <summary>多个排序字段先决定完整顺序，再截取和投影当前页，投影不处理页外记录。</summary>
    [Fact]
    public void SortedProjection_AppliesAllKeysBeforePaging()
    {
        PagingRow[] rows = [new(1, "b"), new(2, "a"), new(3, "b"), new(4, "a"), new(5, "c")];
        var selected = 0;
        var page = rows.Where(static row => row.Id != 5).ToPagedList(
            new BasePageInput { Current = 2, Size = 2, SortField = ["Name asc", "Id desc"] },
            row => { selected++; return row.Id; });

        Assert.Equal(4, page.Total);
        Assert.Equal(2, selected);
        Assert.Equal(new[] { 3, 1 }, page.Records);
    }

    /// <summary>不分页读取仍返回全部匹配记录，越界页和空源维持规范的大小及总页数。</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void NonPositivePageSize_ReturnsAllMatches(int size)
    {
        var source = Enumerable.Range(1, 25).Where(static value => value % 2 != 0);
        var page = source.ToPagedList(new BasePageInput { Current = 0, Size = size });
        Assert.Equal(1, page.Current);
        Assert.Equal(13, page.Size);
        Assert.Equal(13, page.Total);
        Assert.Equal(source, page.Records);

        var beyond = source.ToPagedList(new BasePageInput { Current = 2, Size = size });
        Assert.Equal(13, beyond.Total);
        Assert.Empty(beyond.Records);

        var empty = source.Where(static _ => false).ToPagedList(new BasePageInput { Size = size });
        Assert.Equal(1, empty.Size);
        Assert.Equal(0, empty.Pages);
        Assert.Empty(empty.Records);
    }

    /// <summary>排序样本保留重复主键值，以验证次级排序不会被分页截断。</summary>
    private sealed record PagingRow(int Id, string Name);
}
