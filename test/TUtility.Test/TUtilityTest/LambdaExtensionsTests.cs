using Xunit;

namespace TUtility.Test.CommonTest;

public class LambdaExtensionsTests
{
    private class SortModel
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public double Score { get; set; }
    }

    private static List<SortModel> CreateTestData() =>
    [
        new() { Id = 3, Name = "Charlie", Score = 70.0 },
        new() { Id = 1, Name = "Alice", Score = 90.5 },
        new() { Id = 5, Name = "Eve", Score = 60.0 },
        new() { Id = 2, Name = "Bob", Score = 80.0 },
        new() { Id = 4, Name = "David", Score = 95.0 },
    ];

    #region Sort

    [Fact]
    public void Sort_SingleAsc_ShouldSortAscending()
    {
        var data = CreateTestData();
        var sorted = data.Sort(["Id"]).ToList();
        Assert.Equal(1, sorted[0].Id);
        Assert.Equal(2, sorted[1].Id);
        Assert.Equal(3, sorted[2].Id);
        Assert.Equal(4, sorted[3].Id);
        Assert.Equal(5, sorted[4].Id);
    }

    [Fact]
    public void Sort_SingleDesc_ShouldSortDescending()
    {
        var data = CreateTestData();
        var sorted = data.Sort(["Id desc"]).ToList();
        Assert.Equal(5, sorted[0].Id);
        Assert.Equal(4, sorted[1].Id);
        Assert.Equal(3, sorted[2].Id);
        Assert.Equal(2, sorted[3].Id);
        Assert.Equal(1, sorted[4].Id);
    }

    [Fact]
    public void Sort_ByStringProperty_ShouldSortCorrectly()
    {
        var data = CreateTestData();
        var sorted = data.Sort(["Name"]).ToList();
        Assert.Equal("Alice", sorted[0].Name);
        Assert.Equal("Bob", sorted[1].Name);
        Assert.Equal("Charlie", sorted[2].Name);
        Assert.Equal("David", sorted[3].Name);
        Assert.Equal("Eve", sorted[4].Name);
    }

    [Fact]
    public void Sort_ByDoubleProperty_ShouldSortCorrectly()
    {
        var data = CreateTestData();
        var sorted = data.Sort(["Score desc"]).ToList();
        Assert.Equal(95.0, sorted[0].Score);
        Assert.Equal(90.5, sorted[1].Score);
        Assert.Equal(80.0, sorted[2].Score);
        Assert.Equal(70.0, sorted[3].Score);
        Assert.Equal(60.0, sorted[4].Score);
    }

    [Fact]
    public void Sort_EmptyList_ShouldReturnEmpty()
    {
        var data = new List<SortModel>();
        var sorted = data.Sort(["Id"]).ToList();
        Assert.Empty(sorted);
    }

    [Fact]
    public void Sort_EmptySortList_ShouldReturnOriginalOrder()
    {
        var data = CreateTestData();
        var sorted = data.Sort([]).ToList();
        Assert.Equal(3, sorted[0].Id);
    }

    [Fact]
    public void Sort_CaseInsensitiveDesc_ShouldWork()
    {
        var data = CreateTestData();
        var sorted = data.Sort(["Id DESC"]).ToList();
        Assert.Equal(5, sorted[0].Id);
    }

    [Fact]
    public void Sort_DotNotation_ShouldThrowNotSupported()
    {
        var data = CreateTestData();
        Assert.Throws<NotSupportedException>(() => data.Sort(["Some.Nested"]).ToList());
    }

    #endregion

    #region GetPropertyByName

    [Fact]
    public void GetPropertyByName_ExistingProperty_ShouldReturnPropertyInfo()
    {
        var prop = typeof(SortModel).GetPropertyByName("Id");
        Assert.NotNull(prop);
        Assert.Equal("Id", prop.Name);
    }

    [Fact]
    public void GetPropertyByName_NonExistingProperty_ShouldReturnNull()
    {
        var prop = typeof(SortModel).GetPropertyByName("NonExistent");
        Assert.Null(prop);
    }

    #endregion
}
