using Xunit;

namespace TUtility.Test.CommonTest;

public class QueryableExtensionsTests
{
    private class TestItem
    {
        public int Id { get; set; }
        public string? Name { get; set; }
    }

    private static List<TestItem> CreateTestData(int count)
    {
        var list = new List<TestItem>();
        for (int i = 1; i <= count; i++)
            list.Add(new TestItem { Id = i, Name = $"Item{i}" });
        return list;
    }

    #region ToPagedList

    [Fact]
    public void ToPagedList_FirstPage_ShouldReturnCorrectPage()
    {
        var data = CreateTestData(25);
        var input = new BasePageInput { Current = 1, Size = 10 };
        var result = data.ToPagedList(input);

        Assert.Equal(1, result.Current);
        Assert.Equal(10, result.Size);
        Assert.Equal(25, result.Total);
        Assert.Equal(3, result.Pages);
        Assert.True(result.HasNextPages);
        Assert.False(result.HasPrevPages);
        Assert.Equal(10, result.Records.Count());
    }

    [Fact]
    public void ToPagedList_MiddlePage_ShouldReturnCorrectPage()
    {
        var data = CreateTestData(25);
        var input = new BasePageInput { Current = 2, Size = 10 };
        var result = data.ToPagedList(input);

        Assert.Equal(2, result.Current);
        Assert.Equal(25, result.Total);
        Assert.True(result.HasNextPages);
        Assert.True(result.HasPrevPages);
        Assert.Equal(10, result.Records.Count());
    }

    [Fact]
    public void ToPagedList_LastPage_ShouldReturnRemainingItems()
    {
        var data = CreateTestData(25);
        var input = new BasePageInput { Current = 3, Size = 10 };
        var result = data.ToPagedList(input);

        Assert.Equal(3, result.Current);
        Assert.False(result.HasNextPages);
        Assert.True(result.HasPrevPages);
        Assert.Equal(5, result.Records.Count());
    }

    [Fact]
    public void ToPagedList_ExactPageBoundary_ShouldReturnCorrectPages()
    {
        var data = CreateTestData(20);
        var input = new BasePageInput { Current = 2, Size = 10 };
        var result = data.ToPagedList(input);

        Assert.Equal(2, result.Pages);
        Assert.Equal(20, result.Total);
        Assert.False(result.HasNextPages);
        Assert.True(result.HasPrevPages);
    }

    [Fact]
    public void ToPagedList_EmptyData_ShouldReturnEmpty()
    {
        var data = new List<TestItem>();
        var input = new BasePageInput { Current = 1, Size = 10 };
        var result = data.ToPagedList(input);

        Assert.Equal(0, result.Total);
        Assert.Equal(0, result.Pages);
        Assert.Empty(result.Records);
        Assert.False(result.HasNextPages);
        Assert.False(result.HasPrevPages);
    }

    [Fact]
    public void ToPagedList_SingleItem_ShouldReturnSinglePage()
    {
        var data = CreateTestData(1);
        var input = new BasePageInput { Current = 1, Size = 10 };
        var result = data.ToPagedList(input);

        Assert.Equal(1, result.Total);
        Assert.Equal(1, result.Pages);
        Assert.Single(result.Records);
        Assert.False(result.HasNextPages);
        Assert.False(result.HasPrevPages);
    }

    [Fact]
    public void ToPagedList_WithSort_ShouldSortCorrectly()
    {
        var data = CreateTestData(10);
        var input = new BasePageInput { Current = 1, Size = 5, SortField = ["Id desc"] };
        var result = data.ToPagedList(input);

        var records = result.Records.ToList();
        Assert.Equal(10, records[0].Id);
        Assert.Equal(9, records[1].Id);
    }

    [Fact]
    public void ToPagedList_PageBeyondData_ShouldReturnEmptyRecords()
    {
        var data = CreateTestData(5);
        var input = new BasePageInput { Current = 10, Size = 10 };
        var result = data.ToPagedList(input);

        Assert.Equal(5, result.Total);
        Assert.Empty(result.Records);
    }

    [Fact]
    public void ToPagedList_CurrentLessThanOne_ShouldNormalizeToFirstPage()
    {
        var data = CreateTestData(5);
        var input = new BasePageInput { Current = 0, Size = 2 };
        var result = data.ToPagedList(input);

        Assert.Equal(1, result.Current);
        Assert.Equal(2, result.Records.Count);
    }

    [Fact]
    public void ToPagedList_EmptyDataAndZeroPageSize_ShouldNotThrow()
    {
        var data = new List<TestItem>();
        var input = new BasePageInput { Current = 1, Size = 0 };
        var result = data.ToPagedList(input);

        Assert.Equal(0, result.Total);
        Assert.Equal(0, result.Pages);
        Assert.Empty(result.Records);
    }

    #endregion

    /// <summary>筛选后的总数与稳定排序分页一致，完整查询仍保留原排序合同。</summary>
    [Theory]
    [InlineData(1, 2, new[] { 6, 5 })]
    [InlineData(2, 2, new[] { 4, 3 })]
    [InlineData(3, 2, new int[0])]
    public void DynamicFilter_PagingPreservesOrderAndFilteredTotal(int current, int size, int[] expected)
    {
        var input = new BasePageInput
        {
            Current = current,
            Size = size,
            SortField = [nameof(TestItem.Id) + " desc"],
            ConditionalModel = new ConditionalModel
            {
                FieldName = nameof(TestItem.Id),
                FieldValue = System.Text.Json.JsonSerializer.SerializeToElement(2),
                ConditionalType = ConditionalType.GreaterThan
            }
        };
        var data = CreateTestData(6);
        var page = data.GetDynamicFilter(input).ToPagedList(input);
        Assert.Equal(4, page.Total);
        Assert.Equal(expected, page.Records.Select(static item => item.Id));
        Assert.Equal(new[] { 6, 5, 4, 3 }, data.GetDynamicQueryable(input).Select(static item => item.Id));
    }

    #region BasePageInput Defaults

    [Fact]
    public void BasePageInput_DefaultValues_ShouldBeCorrect()
    {
        var input = new BasePageInput();
        Assert.Equal(1, input.Current);
        Assert.Equal(10, input.Size);
        Assert.NotNull(input.SortField);
        Assert.Empty(input.SortField);
        Assert.Null(input.ConditionalModel);
    }

    #endregion

    #region PagedList Properties

    [Fact]
    public void PagedList_Properties_ShouldBeSettable()
    {
        var pagedList = new PagedList<TestItem>
        {
            Current = 2,
            Size = 20,
            Total = 100,
            Pages = 5,
            HasNextPages = true,
            HasPrevPages = true,
            Records = [new TestItem { Id = 1, Name = "Test" }]
        };

        Assert.Equal(2, pagedList.Current);
        Assert.Equal(20, pagedList.Size);
        Assert.Equal(100, pagedList.Total);
        Assert.Equal(5, pagedList.Pages);
        Assert.True(pagedList.HasNextPages);
        Assert.True(pagedList.HasPrevPages);
        Assert.Single(pagedList.Records);
    }

    #endregion
}
