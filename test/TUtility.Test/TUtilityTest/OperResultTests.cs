using Xunit;

namespace TUtility.Test.CommonTest;

public class OperResultTests
{
    #region OperResult<T> Default Constructor

    [Fact]
    public void OperResultT_Default_ShouldBeSuccess()
    {
        var result = new OperResult<int>();
        Assert.True(result.IsSuccess);
        Assert.Null(result.OperCode);
        Assert.Null(result.ErrorMessage);
        Assert.Null(result.Exception);
    }

    #endregion

    #region OperResult<T> Error Constructors

    [Fact]
    public void OperResultT_WithMessage_ShouldBeError()
    {
        var result = new OperResult<int>("Something went wrong");
        Assert.False(result.IsSuccess);
        Assert.Equal(500, result.OperCode);
        Assert.Equal("Something went wrong", result.ErrorMessage);
    }

    [Fact]
    public void OperResultT_WithException_ShouldBeError()
    {
        var ex = new InvalidOperationException("Test exception");
        var result = new OperResult<int>(ex);
        Assert.False(result.IsSuccess);
        Assert.Equal(500, result.OperCode);
        Assert.Equal("Test exception", result.ErrorMessage);
        Assert.Same(ex, result.Exception);
    }

    [Fact]
    public void OperResultT_WithMessageAndException_ShouldUseCustomMessage()
    {
        var ex = new Exception("inner");
        var result = new OperResult<int>("custom msg", ex);
        Assert.Equal("custom msg", result.ErrorMessage);
        Assert.Same(ex, result.Exception);
    }

    #endregion

    #region OperResult<T> Content

    [Fact]
    public void OperResultT_IsSuccess_ContentShouldBeSet()
    {
        var result = new OperResult<string> { Content = "Hello" };
        Assert.True(result.IsSuccess);
        Assert.Equal("Hello", result.Content);
    }

    [Fact]
    public void OperResultT_IsError_ContentShouldBeDefault()
    {
        var result = new OperResult<int>("error");
        Assert.Equal(default, result.Content);
    }

    [Fact]
    public void OperResultT_SetContent_ShouldWork()
    {
        var result = new OperResult<int> { Content = 42 };
        Assert.Equal(42, result.Content);
    }

    #endregion

    #region OperResult<T> Implicit Conversion

    [Fact]
    public void OperResultT_ImplicitConversion_ShouldPreserveError()
    {
        OperResult<int> typed = new("Test error");
        OperResult untyped = typed;
        Assert.Equal(500, untyped.OperCode);
        Assert.Equal("Test error", untyped.ErrorMessage);
    }

    [Fact]
    public void OperResultT_ImplicitConversion_ShouldPreserveSuccess()
    {
        OperResult<int> typed = new() { Content = 42 };
        OperResult untyped = typed;
        Assert.True(untyped.IsSuccess);
    }

    [Fact]
    public void OperResultT_ImplicitConversion_ShouldPreserveException()
    {
        var ex = new Exception("test");
        OperResult<int> typed = new(ex);
        OperResult untyped = typed;
        Assert.Same(ex, untyped.Exception);
    }

    #endregion

    #region OperResult<T> ToString

    [Fact]
    public void OperResultT_ToString_ErrorMessage_ShouldContainMessage()
    {
        var result = new OperResult<int>("some error");
        Assert.Contains("some error", result.ToString());
    }

    [Fact]
    public void OperResultT_ToString_WithException_ShouldContainException()
    {
        var result = new OperResult<int>(new Exception("ex msg"));
        Assert.Contains("ex msg", result.ToString());
    }

    [Fact]
    public void OperResultT_ToString_Success_ShouldBeEmpty()
    {
        var result = new OperResult<int>();
        Assert.Equal(string.Empty, result.ToString());
    }

    [Fact]
    public void OperResultT_ToString_WithMessageAndException_ShouldContainBoth()
    {
        var result = new OperResult<int>("custom message", new Exception("ex msg"));
        var str = result.ToString();
        Assert.Contains("custom message", str);
        Assert.Contains("ex msg", str);
    }

    #endregion

    #region OperResult<T> Copy Constructor

    [Fact]
    public void OperResultT_CopyFromIOperResult_ShouldCopyFields()
    {
        OperResult source = new("source error");
        var result = new OperResult<int>(source);
        Assert.Equal(500, result.OperCode);
        Assert.Equal("source error", result.ErrorMessage);
    }

    [Fact]
    public void OperResultT_CopyFromOperResult_ShouldCopyFields()
    {
        OperResult<int> source = new("source error") { Content = 42 };
        var result = new OperResult<string>(source);
        Assert.Equal(500, result.OperCode);
        Assert.Equal("source error", result.ErrorMessage);
    }

    #endregion

    #region OperResult<T> OperCode

    [Fact]
    public void OperResultT_OperCode_Set_ShouldWork()
    {
        var result = new OperResult<int> { OperCode = 404 };
        Assert.Equal(404, result.OperCode);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void OperResultT_OperCode_Zero_ShouldBeSuccess()
    {
        var result = new OperResult<int> { OperCode = 0 };
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void OperResultT_OperCode_Null_ShouldBeSuccess()
    {
        var result = new OperResult<int> { OperCode = null };
        Assert.True(result.IsSuccess);
    }

    #endregion

    #region OperResultClass

    [Fact]
    public void OperResultClass_Default_ShouldBeSuccess()
    {
        var result = new OperResultClass();
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void OperResultClass_WithMessage_ShouldBeError()
    {
        var result = new OperResultClass("error");
        Assert.False(result.IsSuccess);
        Assert.Equal(500, result.OperCode);
    }

    [Fact]
    public void OperResultClass_WithException_ShouldBeError()
    {
        var ex = new Exception("test");
        var result = new OperResultClass(ex);
        Assert.False(result.IsSuccess);
        Assert.Same(ex, result.Exception);
    }

    [Fact]
    public void OperResultClass_CreateSuccessResult_ShouldBeSuccess()
    {
        var result = OperResultClass.CreateSuccessResult(42);
        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Content);
    }

    [Fact]
    public void OperResultClass_CreateSuccessResult_ReferenceType_ShouldWork()
    {
        var result = OperResultClass.CreateSuccessResult("hello");
        Assert.True(result.IsSuccess);
        Assert.Equal("hello", result.Content);
    }

    #endregion

    #region OperResult (non-generic struct)

    [Fact]
    public void OperResult_Success_ShouldBeSuccess()
    {
        var result = OperResult.Success;
        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void OperResult_Timeout_ShouldBeError()
    {
        var result = OperResult.Timeout;
        Assert.False(result.IsSuccess);
        Assert.Equal("Timeout", result.ErrorMessage);
    }

    [Fact]
    public void OperResult_Cancel_ShouldBeError()
    {
        var result = OperResult.Cancel;
        Assert.False(result.IsSuccess);
        Assert.Equal("Cancel", result.ErrorMessage);
    }

    [Fact]
    public void OperResult_UnknownFail_ShouldBeError()
    {
        var result = OperResult.UnknownFail;
        Assert.False(result.IsSuccess);
        Assert.Equal("Unknown", result.ErrorMessage);
    }

    [Fact]
    public void OperResult_WithMessage_ShouldBeError()
    {
        var result = new OperResult("fail");
        Assert.False(result.IsSuccess);
        Assert.Equal("fail", result.ErrorMessage);
    }

    [Fact]
    public void OperResult_WithException_ShouldBeError()
    {
        var ex = new Exception("test");
        var result = new OperResult(ex);
        Assert.False(result.IsSuccess);
        Assert.Same(ex, result.Exception);
    }

    [Fact]
    public void OperResult_CreateSuccessResult_ShouldReturnSuccess()
    {
        var result = OperResult.CreateSuccessResult(42);
        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Content);
    }

    [Fact]
    public void OperResult_CreateSuccessResult_ReferenceType_ShouldWork()
    {
        var result = OperResult.CreateSuccessResult("test");
        Assert.True(result.IsSuccess);
        Assert.Equal("test", result.Content);
    }

    [Fact]
    public void OperResult_CopyConstructor_ShouldCopyFields()
    {
        OperResult<int> source = new("error");
        var result = new OperResult(source);
        Assert.Equal(500, result.OperCode);
        Assert.Equal("error", result.ErrorMessage);
    }

    #endregion

    #region OperResult<T,T2>

    [Fact]
    public void OperResultTT2_Default_ShouldBeSuccess()
    {
        var result = new OperResult<int, string>();
        Assert.True(result.IsSuccess);
        Assert.Equal(default, result.Content);
        Assert.Null(result.Content2);
    }

    [Fact]
    public void OperResultTT2_WithMessage_ShouldBeError()
    {
        var result = new OperResult<int, string>("error");
        Assert.False(result.IsSuccess);
        Assert.Equal(500, result.OperCode);
    }

    [Fact]
    public void OperResultTT2_Content_ShouldBeSettable()
    {
        var result = new OperResult<int, string>
        {
            Content = 1,
            Content2 = "hello"
        };
        Assert.Equal(1, result.Content);
        Assert.Equal("hello", result.Content2);
    }

    [Fact]
    public void OperResultTT2_WithException_ShouldBeError()
    {
        var ex = new Exception("test");
        var result = new OperResult<int, string>(ex);
        Assert.False(result.IsSuccess);
        Assert.Same(ex, result.Exception);
    }

    [Fact]
    public void OperResultTT2_ToString_ShouldWork()
    {
        var result = new OperResult<int, string>("error message");
        Assert.Contains("error message", result.ToString());
    }

    [Fact]
    public void OperResultTT2_CopyFromIOperResult_ShouldWork()
    {
        OperResult source = new("source error");
        var result = new OperResult<int, string>(source);
        Assert.Equal(500, result.OperCode);
        Assert.Equal("source error", result.ErrorMessage);
    }

    #endregion

    #region OperResult<T,T2,T3>

    [Fact]
    public void OperResultTT2T3_Default_ShouldBeSuccess()
    {
        var result = new OperResult<int, string, bool>();
        Assert.True(result.IsSuccess);
        Assert.Equal(default, result.Content);
        Assert.Null(result.Content2);
        Assert.Equal(default, result.Content3);
    }

    [Fact]
    public void OperResultTT2T3_WithMessage_ShouldBeError()
    {
        var result = new OperResult<int, string, bool>("error");
        Assert.False(result.IsSuccess);
        Assert.Equal(500, result.OperCode);
    }

    [Fact]
    public void OperResultTT2T3_Content_ShouldBeSettable()
    {
        var result = new OperResult<int, string, bool>
        {
            Content = 1,
            Content2 = "hello",
            Content3 = true
        };
        Assert.Equal(1, result.Content);
        Assert.Equal("hello", result.Content2);
        Assert.True(result.Content3);
    }

    [Fact]
    public void OperResultTT2T3_WithException_ShouldBeError()
    {
        var ex = new Exception("test");
        var result = new OperResult<int, string, bool>(ex);
        Assert.False(result.IsSuccess);
        Assert.Same(ex, result.Exception);
    }

    [Fact]
    public void OperResultTT2T3_ToString_ShouldWork()
    {
        var result = new OperResult<int, string, bool>("error message");
        Assert.Contains("error message", result.ToString());
    }

    [Fact]
    public void OperResultTT2T3_CopyFromIOperResult_ShouldWork()
    {
        OperResult source = new("source error");
        var result = new OperResult<int, string, bool>(source);
        Assert.Equal(500, result.OperCode);
        Assert.Equal("source error", result.ErrorMessage);
    }

    #endregion
}
