using Xunit;

namespace TUtility.Test.CommonTest;

public class UnifyResultTests
{
    [Fact]
    public void UnifyResult_DefaultValues_ShouldBeDefault()
    {
        var result = new UnifyResult<string>();
        Assert.Equal(0, result.Code);
        Assert.Null(result.Data);
        Assert.Null(result.Msg);
        Assert.Equal(default, result.Time);
    }

    [Fact]
    public void UnifyResult_SetProperties_ShouldRetainValues()
    {
        var now = DateTime.UtcNow;
        var result = new UnifyResult<int>
        {
            Code = 200,
            Data = 42,
            Msg = "OK",
            Time = now
        };

        Assert.Equal(200, result.Code);
        Assert.Equal(42, result.Data);
        Assert.Equal("OK", result.Msg);
        Assert.Equal(now, result.Time);
    }

    [Fact]
    public void UnifyResult_WithReferenceType_ShouldWork()
    {
        var data = new List<string> { "a", "b" };
        var result = new UnifyResult<List<string>>
        {
            Code = 200,
            Data = data,
            Msg = "Success"
        };

        Assert.NotNull(result.Data);
        Assert.Equal(2, result.Data.Count);
    }

    [Fact]
    public void UnifyResult_ErrorResult_ShouldWork()
    {
        var result = new UnifyResult<object>
        {
            Code = 500,
            Data = null,
            Msg = "Internal Server Error",
            Time = DateTime.UtcNow
        };

        Assert.Equal(500, result.Code);
        Assert.Null(result.Data);
        Assert.Equal("Internal Server Error", result.Msg);
    }
}
