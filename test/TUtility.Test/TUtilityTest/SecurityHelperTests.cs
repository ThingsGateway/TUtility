using System.Text;
using Xunit;

namespace TUtility.Test.CommonTest;

public class SecurityHelperTests
{
    #region MD5

    [Fact]
    public void MD5_ByteArray_ShouldReturnCorrectHash()
    {
        var data = Encoding.UTF8.GetBytes("hello world");
        var hash = data.MD5();
        Assert.Equal(16, hash.Length);
    }

    [Fact]
    public void MD5_String_ShouldReturnCorrectHash()
    {
        var hash = "hello world".MD5();
        Assert.Equal(32, hash.Length);
        Assert.Equal("5EB63BBBE01EEED093CB22BB8F5ACDC3", hash);
    }

    [Fact]
    public void MD5_EmptyString_ShouldReturnCorrectHash()
    {
        var hash = "".MD5();
        Assert.Equal("D41D8CD98F00B204E9800998ECF8427E", hash);
    }

    [Fact]
    public void MD5_SameInput_ShouldReturnSameHash()
    {
        var hash1 = "test".MD5();
        var hash2 = "test".MD5();
        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public void MD5_DifferentInput_ShouldReturnDifferentHash()
    {
        var hash1 = "test1".MD5();
        var hash2 = "test2".MD5();
        Assert.NotEqual(hash1, hash2);
    }

    #endregion

    #region MD5_16

    [Fact]
    public void MD5_16_ShouldReturn16Characters()
    {
        var hash = "hello".MD5_16();
        Assert.Equal(16, hash.Length);
    }

    [Fact]
    public void MD5_16_ShouldBeSubsetOfMD5()
    {
        var fullHash = "hello".MD5();
        var shortHash = "hello".MD5_16();
        Assert.StartsWith(shortHash, fullHash);
    }

    #endregion

    #region Crc

    [Fact]
    public void Crc_ByteArray_ShouldReturnValue()
    {
        var data = Encoding.UTF8.GetBytes("test");
        var crc = data.Crc();
        Assert.True(crc != 0);
    }

    [Fact]
    public void Crc_SameInput_ShouldReturnSameValue()
    {
        var data = Encoding.UTF8.GetBytes("test");
        var crc1 = data.Crc();
        var crc2 = data.Crc();
        Assert.Equal(crc1, crc2);
    }

    #endregion

    #region Crc16

    [Fact]
    public void Crc16_ByteArray_ShouldReturnValue()
    {
        var data = Encoding.UTF8.GetBytes("test");
        var crc = data.Crc16();
        Assert.True(crc != 0);
    }

    [Fact]
    public void Crc16_SameInput_ShouldReturnSameValue()
    {
        var data = Encoding.UTF8.GetBytes("test");
        var crc1 = data.Crc16();
        var crc2 = data.Crc16();
        Assert.Equal(crc1, crc2);
    }

    #endregion

    #region SHA256

    [Fact]
    public void SHA256_WithKey_ShouldReturnCorrectLength()
    {
        var data = Encoding.UTF8.GetBytes("test data");
        var key = Encoding.UTF8.GetBytes("secret key");
        var hash = data.SHA256(key);
        Assert.Equal(32, hash.Length);
    }

    [Fact]
    public void SHA256_SameInputAndKey_ShouldReturnSameHash()
    {
        var data = Encoding.UTF8.GetBytes("test data");
        var key = Encoding.UTF8.GetBytes("secret key");
        var hash1 = data.SHA256(key);
        var hash2 = data.SHA256(key);
        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public void SHA256_DifferentKey_ShouldReturnDifferentHash()
    {
        var data = Encoding.UTF8.GetBytes("test data");
        var key1 = Encoding.UTF8.GetBytes("key1");
        var key2 = Encoding.UTF8.GetBytes("key2");
        var hash1 = data.SHA256(key1);
        var hash2 = data.SHA256(key2);
        Assert.NotEqual(hash1, hash2);
    }

    #endregion

    #region Murmur128

    [Fact]
    public void Murmur128_ShouldReturn16Bytes()
    {
        var data = Encoding.UTF8.GetBytes("test");
        var hash = data.Murmur128();
        Assert.Equal(16, hash.Length);
    }

    [Fact]
    public void Murmur128_SameInput_ShouldReturnSameHash()
    {
        var data = Encoding.UTF8.GetBytes("test");
        var hash1 = data.Murmur128();
        var hash2 = data.Murmur128();
        Assert.Equal(hash1, hash2);
    }

    [Fact]
    public void Murmur128_DifferentSeed_ShouldReturnDifferentHash()
    {
        var data = Encoding.UTF8.GetBytes("test");
        var hash1 = data.Murmur128(0);
        var hash2 = data.Murmur128(123);
        Assert.NotEqual(hash1, hash2);
    }

    #endregion
}
