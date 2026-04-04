using Xunit;

namespace TUtility.Test.CommonTest;

public class ImportPreviewOutputTests
{
    #region ImportPreviewResult

    [Fact]
    public void ImportPreviewResult_DefaultConstructor_ShouldSetDefaults()
    {
        var result = new ImportPreviewResult();
        Assert.Equal(0, result.Row);
        Assert.False(result.Success);
        Assert.Null(result.ErrorMessage);
    }

    [Fact]
    public void ImportPreviewResult_ParameterizedConstructor_ShouldSetValues()
    {
        var result = new ImportPreviewResult(5, true, "");
        Assert.Equal(5, result.Row);
        Assert.True(result.Success);
        Assert.Equal("", result.ErrorMessage);
    }

    [Fact]
    public void ImportPreviewResult_ErrorCase_ShouldSetErrorMessage()
    {
        var result = new ImportPreviewResult(3, false, "Column A is required");
        Assert.Equal(3, result.Row);
        Assert.False(result.Success);
        Assert.Equal("Column A is required", result.ErrorMessage);
    }

    #endregion

    #region ImportPreviewOutputBase

    [Fact]
    public void ImportPreviewOutputBase_DataCount_ShouldReflectResultsCount()
    {
        var output = new ImportPreviewOutputBase();
        Assert.Equal(0, output.DataCount);

        output.Results.Add(new ImportPreviewResult(1, true, ""));
        output.Results.Add(new ImportPreviewResult(2, false, "Error"));
        Assert.Equal(2, output.DataCount);
    }

    [Fact]
    public void ImportPreviewOutputBase_HasError_ShouldBeSettable()
    {
        var output = new ImportPreviewOutputBase();
        Assert.False(output.HasError);

        output.HasError = true;
        Assert.True(output.HasError);
    }

    #endregion

    #region ImportPreviewOutput<T>

    [Fact]
    public void ImportPreviewOutput_Data_ShouldBeInitializedEmpty()
    {
        var output = new ImportPreviewOutput<TestDto>();
        Assert.NotNull(output.Data);
        Assert.Empty(output.Data);
    }

    [Fact]
    public void ImportPreviewOutput_ShouldSupportAddingData()
    {
        var output = new ImportPreviewOutput<TestDto>();
        output.Data["key1"] = new TestDto { Value = "test" };
        Assert.Single(output.Data);
        Assert.Equal("test", output.Data["key1"].Value);
    }

    #endregion

    #region ImportPreviewListOutput<T>

    [Fact]
    public void ImportPreviewListOutput_Data_ShouldBeInitializedEmpty()
    {
        var output = new ImportPreviewListOutput<TestDto>();
        Assert.NotNull(output.Data);
        Assert.Empty(output.Data);
    }

    [Fact]
    public void ImportPreviewListOutput_ShouldSupportAddingData()
    {
        var output = new ImportPreviewListOutput<TestDto>();
        output.Data.Add(new TestDto { Value = "a" });
        output.Data.Add(new TestDto { Value = "b" });
        Assert.Equal(2, output.Data.Count);
    }

    #endregion

    private class TestDto
    {
        public string? Value { get; set; }
    }
}
