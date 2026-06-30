using Xunit;

namespace TUtility.Test.CommonTest;

public class IOHelperTests
{
    #region ReadBytes

    [Fact]
    public void ReadBytes_SpecificLength_ShouldReturnExactBytes()
    {
        var data = new byte[] { 1, 2, 3, 4, 5 };
        using var ms = new MemoryStream(data);

        var result = ms.ReadBytes(3);

        Assert.Equal(3, result.Length);
        Assert.Equal(new byte[] { 1, 2, 3 }, result);
    }

    [Fact]
    public void ReadBytes_AllBytes_ShouldReturnAll()
    {
        var data = new byte[] { 10, 20, 30 };
        using var ms = new MemoryStream(data);

        var result = ms.ReadBytes(-1);

        Assert.Equal(data, result);
    }

    [Fact]
    public void ReadBytes_ZeroLength_ShouldReturnEmpty()
    {
        using var ms = new MemoryStream(new byte[] { 1, 2, 3 });
        var result = ms.ReadBytes(0);
        Assert.Empty(result);
    }

    [Fact]
    public void ReadBytes_LengthExceedsStream_ShouldThrow()
    {
        var data = new byte[] { 1, 2, 3 };
        using var ms = new MemoryStream(data);

        Assert.Throws<Exception>(() => ms.ReadBytes(10));
    }

    [Fact]
    public void ReadBytes_FromMiddleOfStream_ShouldReadRemainder()
    {
        var data = new byte[] { 1, 2, 3, 4, 5 };
        using var ms = new MemoryStream(data);
        ms.Position = 2;

        var result = ms.ReadBytes(-1);

        Assert.Equal(new byte[] { 3, 4, 5 }, result);
    }

    #endregion

    #region ToStr

    [Fact]
    public void ToStr_ShouldConvertToString()
    {
        var text = "Hello, World!";
        var data = System.Text.Encoding.UTF8.GetBytes(text);
        using var ms = new MemoryStream(data);

        var result = ms.ToStr();

        Assert.Equal(text, result);
    }

    [Fact]
    public void ToStr_EmptyStream_ShouldReturnEmpty()
    {
        using var ms = new MemoryStream(Array.Empty<byte>());
        var result = ms.ToStr();
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void ToStr_NullStream_ShouldReturnEmpty()
    {
        Stream stream = null!;
        var result = stream.ToStr();
        Assert.Equal(string.Empty, result);
    }

    [Fact]
    public void ToStr_WithEncoding_ShouldUseSpecifiedEncoding()
    {
        var text = "测试中文";
        var encoding = System.Text.Encoding.UTF8;
        var data = encoding.GetBytes(text);
        using var ms = new MemoryStream(data);

        var result = ms.ToStr(encoding);

        Assert.Equal(text, result);
    }

    #endregion
}
