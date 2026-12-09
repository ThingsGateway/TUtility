using Xunit;

namespace TUtility.Test.CommonTest;

public class StringOrdinalIgnoreCaseEqualityComparerTests
{
    private readonly StringOrdinalIgnoreCaseEqualityComparer _comparer = StringOrdinalIgnoreCaseEqualityComparer.Default;

    #region Equals

    [Fact]
    public void Equals_SameCase_ShouldReturnTrue()
    {
        Assert.True(_comparer.Equals("Hello", "Hello"));
    }

    [Fact]
    public void Equals_DifferentCase_ShouldReturnTrue()
    {
        Assert.True(_comparer.Equals("Hello", "hello"));
        Assert.True(_comparer.Equals("HELLO", "hello"));
    }

    [Fact]
    public void Equals_DifferentStrings_ShouldReturnFalse()
    {
        Assert.False(_comparer.Equals("Hello", "World"));
    }

    [Fact]
    public void Equals_NullAndNull_ShouldReturnTrue()
    {
        Assert.True(_comparer.Equals(null, null));
    }

    [Fact]
    public void Equals_NullAndNonNull_ShouldReturnFalse()
    {
        Assert.False(_comparer.Equals(null, "Hello"));
    }

    [Fact]
    public void Equals_EmptyStrings_ShouldReturnTrue()
    {
        Assert.True(_comparer.Equals("", ""));
    }

    #endregion

    /// <summary>区域性变化不能使序号忽略大小写相等的键进入不同哈希桶。</summary>
    [Fact]
    public void Dictionary_TurkishCulture_ShouldResolveOrdinalEquivalentKeys()
    {
        var original = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
            var dictionary = new Dictionary<string, int>(_comparer) { ["file"] = 7 };
            Assert.Equal(7, dictionary["FILE"]);
            Assert.Equal(_comparer.GetHashCode("file"), _comparer.GetHashCode("FILE"));
            Assert.False(_comparer.Equals("file", "fıle"));
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = original;
        }
    }

    #region GetHashCode

    [Fact]
    public void GetHashCode_SameCaseSameValue_ShouldReturnSameHash()
    {
        var hash1 = _comparer.GetHashCode("Hello");
        var hash2 = _comparer.GetHashCode("Hello");
        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public void GetHashCode_DifferentCaseSameValue_ShouldReturnSameHash()
    {
        var hash1 = _comparer.GetHashCode("Hello");
        var hash2 = _comparer.GetHashCode("HELLO");
        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public void GetHashCode_Null_ShouldReturnZero()
    {
        Assert.Equal(0, _comparer.GetHashCode(null!));
    }

    #endregion

    #region Dictionary Usage

    [Fact]
    public void Dictionary_WithComparer_ShouldBeCaseInsensitive()
    {
        var dict = new Dictionary<string, int>(StringOrdinalIgnoreCaseEqualityComparer.Default)
        {
            { "Key", 1 }
        };

        Assert.True(dict.ContainsKey("KEY"));
        Assert.True(dict.ContainsKey("key"));
        Assert.Equal(1, dict["key"]);
    }

    #endregion
}
