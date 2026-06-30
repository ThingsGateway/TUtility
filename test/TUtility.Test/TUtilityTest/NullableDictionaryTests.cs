using Xunit;

namespace TUtility.Test.CommonTest;

public class NullableDictionaryTests
{
    #region Indexer Get

    [Fact]
    public void Indexer_ExistingKey_ShouldReturnValue()
    {
        var dict = new NullableDictionary<string, int> { { "a", 1 } };
        Assert.Equal(1, dict["a"]);
    }

    [Fact]
    public void Indexer_MissingKey_ShouldReturnDefault()
    {
        var dict = new NullableDictionary<string, int>();
        Assert.Equal(0, dict["missing"]);
    }

    [Fact]
    public void Indexer_MissingKey_ReferenceType_ShouldReturnNull()
    {
        var dict = new NullableDictionary<string, string>();
        Assert.Null(dict["missing"]);
    }

    #endregion

    #region Indexer Set

    [Fact]
    public void Indexer_Set_ShouldStoreValue()
    {
        var dict = new NullableDictionary<string, int>();
        dict["key"] = 42;
        Assert.Equal(42, dict["key"]);
    }

    [Fact]
    public void Indexer_SetNull_ShouldNotThrow()
    {
        var dict = new NullableDictionary<string, string>();
        dict["key"] = null!;
        Assert.Null(dict["key"]);
    }

    [Fact]
    public void Indexer_OverwriteExisting_ShouldUpdate()
    {
        var dict = new NullableDictionary<string, int> { { "key", 1 } };
        dict["key"] = 2;
        Assert.Equal(2, dict["key"]);
    }

    #endregion

    #region Constructors

    [Fact]
    public void Constructor_Default_ShouldCreateEmpty()
    {
        var dict = new NullableDictionary<string, int>();
        Assert.Empty(dict);
    }

    [Fact]
    public void Constructor_WithComparer_ShouldUseComparer()
    {
        var dict = new NullableDictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        dict["Key"] = 1;
        Assert.Equal(1, dict["key"]);
    }

    [Fact]
    public void Constructor_WithDictionary_ShouldCopyEntries()
    {
        var source = new Dictionary<string, int> { { "a", 1 }, { "b", 2 } };
        var dict = new NullableDictionary<string, int>(source);
        Assert.Equal(2, dict.Count);
        Assert.Equal(1, dict["a"]);
    }

    [Fact]
    public void Constructor_WithDictionaryAndComparer_ShouldWork()
    {
        var source = new Dictionary<string, int> { { "a", 1 } };
        var dict = new NullableDictionary<string, int>(source, StringComparer.OrdinalIgnoreCase);
        Assert.Equal(1, dict["A"]);
    }

    #endregion

    #region Multiple Access Patterns

    [Fact]
    public void MultipleMissingKeys_ShouldAllReturnDefault()
    {
        var dict = new NullableDictionary<int, string>();
        Assert.Null(dict[1]);
        Assert.Null(dict[2]);
        Assert.Null(dict[999]);
    }

    [Fact]
    public void MixOfExistingAndMissing_ShouldWorkCorrectly()
    {
        var dict = new NullableDictionary<string, int>
        {
            { "exists", 100 }
        };
        Assert.Equal(100, dict["exists"]);
        Assert.Equal(0, dict["missing"]);
    }

    #endregion
}
