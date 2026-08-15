using System.ComponentModel.DataAnnotations;

using Xunit;

namespace TUtility.Test.CommonTest;

public class UriValidationAttributeTests
{
    private readonly UriValidationAttribute _attribute = new();

    #region Valid Inputs

    [Fact]
    public void IsValid_NullValue_ShouldReturnSuccess()
    {
        var result = _attribute.GetValidationResult(null, new ValidationContext(new object()));
        Assert.Equal(ValidationResult.Success, result);
    }

    [Fact]
    public void IsValid_EmptyString_ShouldReturnSuccess()
    {
        var result = _attribute.GetValidationResult("", new ValidationContext(new object()));
        Assert.Equal(ValidationResult.Success, result);
    }

    [Fact]
    public void IsValid_Whitespace_ShouldReturnSuccess()
    {
        var result = _attribute.GetValidationResult("   ", new ValidationContext(new object()));
        Assert.Equal(ValidationResult.Success, result);
    }

    [Fact]
    public void IsValid_ValidPort_ShouldReturnSuccess()
    {
        var result = _attribute.GetValidationResult("8080", new ValidationContext(new object()));
        Assert.Equal(ValidationResult.Success, result);
    }

    [Fact]
    public void IsValid_ValidIPv4_ShouldReturnSuccess()
    {
        var result = _attribute.GetValidationResult("192.168.1.1", new ValidationContext(new object()));
        Assert.Equal(ValidationResult.Success, result);
    }

    [Fact]
    public void IsValid_ValidIPv4WithPort_ShouldReturnSuccess()
    {
        var result = _attribute.GetValidationResult("192.168.1.1:8080", new ValidationContext(new object()));
        Assert.Equal(ValidationResult.Success, result);
    }

    [Fact]
    public void IsValid_ValidDomain_ShouldReturnSuccess()
    {
        var result = _attribute.GetValidationResult("http://example.com", new ValidationContext(new object()));
        Assert.Equal(ValidationResult.Success, result);
    }

    [Fact]
    public void IsValid_ValidDomainWithPort_ShouldReturnSuccess()
    {
        var result = _attribute.GetValidationResult("https://example.com:443", new ValidationContext(new object()));
        Assert.Equal(ValidationResult.Success, result);
    }

    #endregion

    #region Invalid Inputs

    [Fact]
    public void IsValid_InvalidPort_TooLow_ShouldReturnError()
    {
        var result = _attribute.GetValidationResult("0", new ValidationContext(new object()));
        Assert.NotEqual(ValidationResult.Success, result);
    }

    [Fact]
    public void IsValid_InvalidPort_TooHigh_ShouldReturnError()
    {
        var result = _attribute.GetValidationResult("65536", new ValidationContext(new object()));
        Assert.NotEqual(ValidationResult.Success, result);
    }

    [Fact]
    public void IsValid_InvalidIPv4_SegmentTooHigh_ShouldReturnError()
    {
        var result = _attribute.GetValidationResult("192.168.1.256", new ValidationContext(new object()));
        Assert.NotEqual(ValidationResult.Success, result);
    }

    [Fact]
    public void IsValid_InvalidIPv4_NotEnoughSegments_ShouldReturnError()
    {
        var result = _attribute.GetValidationResult("192.168.1", new ValidationContext(new object()));
        Assert.NotEqual(ValidationResult.Success, result);
    }

    [Fact]
    public void IsValid_InvalidString_ShouldReturnError()
    {
        var result = _attribute.GetValidationResult("not-a-valid-uri", new ValidationContext(new object()));
        Assert.NotEqual(ValidationResult.Success, result);
    }

    #endregion
}
