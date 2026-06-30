using Xunit;

namespace TUtility.Test.CommonTest;

public class RandomHelperTests
{
    #region CreateLetter

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(20)]
    public void CreateLetter_ShouldReturnCorrectLength(int length)
    {
        var result = RandomHelper.CreateLetter(length);
        Assert.Equal(length, result.Length);
    }

    [Fact]
    public void CreateLetter_ShouldContainOnlyLetters()
    {
        var result = RandomHelper.CreateLetter(100);
        Assert.All(result.ToCharArray(), c => Assert.True(char.IsLetter(c)));
    }

    [Fact]
    public void CreateLetter_ZeroLength_ShouldReturnEmpty()
    {
        var result = RandomHelper.CreateLetter(0);
        Assert.Equal(string.Empty, result);
    }

    #endregion

    #region CreateLetterAndNumber

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(50)]
    public void CreateLetterAndNumber_ShouldReturnCorrectLength(int length)
    {
        var result = RandomHelper.CreateLetterAndNumber(length);
        Assert.Equal(length, result.Length);
    }

    [Fact]
    public void CreateLetterAndNumber_ShouldContainOnlyLettersOrDigits()
    {
        var result = RandomHelper.CreateLetterAndNumber(200);
        Assert.All(result.ToCharArray(), c => Assert.True(char.IsLetterOrDigit(c)));
    }

    #endregion

    #region CreateLetterAndNumberLower

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public void CreateLetterAndNumberLower_ShouldReturnCorrectLength(int length)
    {
        var result = RandomHelper.CreateLetterAndNumberLower(length);
        Assert.Equal(length, result.Length);
    }

    [Fact]
    public void CreateLetterAndNumberLower_ShouldContainOnlyLowerOrDigits()
    {
        var result = RandomHelper.CreateLetterAndNumberLower(200);
        Assert.All(result.ToCharArray(), c => Assert.True(char.IsLower(c) || char.IsDigit(c)));
    }

    #endregion

    #region CreateRandomString

    [Theory]
    [InlineData(1)]
    [InlineData(14)]
    [InlineData(30)]
    public void CreateRandomString_ShouldReturnCorrectLength(int length)
    {
        var result = RandomHelper.CreateRandomString(length);
        Assert.Equal(length, result.Length);
    }

    [Fact]
    public void CreateRandomString_ShouldContainOnlyLettersOrDigits()
    {
        var result = RandomHelper.CreateRandomString(200);
        Assert.All(result.ToCharArray(), c => Assert.True(char.IsLetterOrDigit(c)));
    }

    #endregion

    #region CreateNum

    [Fact]
    public void CreateNum_NoParam_ShouldReturnSingleDigit()
    {
        var result = RandomHelper.CreateNum();
        Assert.InRange(result, 0, 9);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void CreateNum_WithLength_ShouldReturnCorrectLength(int length)
    {
        var result = RandomHelper.CreateNum(length);
        Assert.Equal(length, result.Length);
        Assert.All(result.ToCharArray(), c => Assert.True(char.IsDigit(c)));
    }

    #endregion

    #region CreateBigAbc / CreateSmallAbc

    [Fact]
    public void CreateBigAbc_ShouldReturnSingleUpperLetter()
    {
        var result = RandomHelper.CreateBigAbc();
        Assert.Equal(1, result.Length);
        Assert.True(char.IsUpper(result[0]));
    }

    [Fact]
    public void CreateSmallAbc_ShouldReturnSingleLowerLetter()
    {
        var result = RandomHelper.CreateSmallAbc();
        Assert.Equal(1, result.Length);
        Assert.True(char.IsLower(result[0]));
    }

    #endregion
}
