using Xunit;

namespace TUtility.Test.CommonTest;

public class MinValueAttributeTests
{
    private readonly MinValueAttribute _attr = new(10);

    [Theory]
    [InlineData(10)]
    [InlineData(11)]
    [InlineData(100)]
    [InlineData(ulong.MaxValue)]
    public void IsValid_ValueAboveOrEqual_ShouldReturnTrue(ulong value)
    {
        // MinValueAttribute checks if input >= MinValue via .ToDecimal()
        Assert.True(_attr.IsValid(value));
    }

    [Fact]
    public void IsValid_ValueBelow_ShouldReturnFalse()
    {
        Assert.False(_attr.IsValid(5));
    }

    [Fact]
    public void IsValid_Zero_ShouldReturnFalse()
    {
        Assert.False(_attr.IsValid(0));
    }

    [Fact]
    public void IsValid_Null_ShouldReturnFalse()
    {
        Assert.False(_attr.IsValid(null));
    }

    [Fact]
    public void IsValid_ExactMinValue_ShouldReturnTrue()
    {
        var attr = new MinValueAttribute(0);
        Assert.True(attr.IsValid(0));
    }

    [Fact]
    public void IsValid_IntegerType_ShouldWork()
    {
        Assert.True(_attr.IsValid(10));
        Assert.True(_attr.IsValid(20));
        Assert.False(_attr.IsValid(9));
    }
}
