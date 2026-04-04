using Xunit;

namespace TUtility.Test.CommonTest;

public class OperResultExtensionTests
{
    [Fact]
    public void GetOperResult_FromGenericOperResult_CopiesCommonFieldsAndContent()
    {
        var exception = new InvalidOperationException("boom");
        IOperResult data = new OperResult<string>
        {
            OperCode = 500,
            ErrorMessage = "failed",
            Exception = exception,
            Content = "payload"
        };

        var result = data.GetOperResult();

        Assert.Equal(500, result.OperCode);
        Assert.Equal("failed", result.ErrorMessage);
        Assert.Same(exception, result.Exception);
        Assert.Equal("payload", result.Content);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void GetOperResult_FromNonGenericOperResult_CopiesCommonFieldsOnly()
    {
        var exception = new InvalidOperationException("boom");
        IOperResult data = new OperResult
        {
            OperCode = 123,
            ErrorMessage = "failed",
            Exception = exception
        };

        var result = data.GetOperResult();

        Assert.Equal(123, result.OperCode);
        Assert.Equal("failed", result.ErrorMessage);
        Assert.Same(exception, result.Exception);
        Assert.Null(result.Content);
        Assert.False(result.IsSuccess);
    }
}
