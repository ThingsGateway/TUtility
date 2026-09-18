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
        var result = _attribute.GetValidationResult("not a valid uri", new ValidationContext(new object()));
        Assert.NotEqual(ValidationResult.Success, result);
    }

    /// <summary>
    /// 域名和 IP 的协议前缀、端口彼此独立可选，校验不依赖域名是否能在当前网络解析。
    /// </summary>
    [Theory]
    [InlineData("")]
    [InlineData("tcp://")]
    [InlineData("mqtt://")]
    [InlineData("http://")]
    [InlineData("https://")]
    [InlineData("ssl://")]
    [InlineData("udp://")]
    [InlineData("ws://")]
    [InlineData("wss://")]
    [InlineData("opc.tcp://")]
    [InlineData("custom+v1://")]
    [InlineData("MQTT://")]
    [InlineData("1tcp://")]
    [InlineData("abc_123://")]
    [InlineData("自定义协议://")]
    [InlineData("任意 前缀@#://")]
    public void IsValid_OptionalSchemeAndPort_ShouldReturnSuccess(string prefix)
    {
        foreach (var host in new[] { "example.com", "gateway-1.example.com", "localhost", "gateway-1", "例子.测试", "xn--fsqu00a.xn--0zwm56d", "example.com.", "127.0.0.1", "[::]", "[2001:db8::1]", "[::ffff:192.0.2.1]" })
            foreach (var port in new[] { "", ":1", ":502", ":65535" })
            {
                var endpoint = $"{prefix}{host}{port}";
                Assert.Null(_attribute.GetValidationResult(endpoint, new ValidationContext(new object())));
            }
    }

    /// <summary>
    /// 域名支持不能放行越界端口、无效 IP、非法域名标签及包含其他 URL 部分的通道端点。
    /// </summary>
    [Theory]
    [InlineData("example.com:0")]
    [InlineData("tcp://example.com:65536")]
    [InlineData("mqtt://example.com:999999999999")]
    [InlineData("https://127.0.0.1:0")]
    [InlineData("[::1]:65536")]
    [InlineData("example.com:")]
    [InlineData("example.com:-1")]
    [InlineData("example.com:abc")]
    [InlineData("999999999999")]
    [InlineData("tcp://192.168.1.256:502")]
    [InlineData("tcp://192.168.1:502")]
    [InlineData("[:::1]:502")]
    [InlineData("[127.0.0.1]:502")]
    [InlineData("::1")]
    [InlineData("-gateway.example.com")]
    [InlineData("gateway-.example.com")]
    [InlineData("gateway..example.com")]
    [InlineData("gateway_name.example.com")]
    [InlineData("tcp://")]
    [InlineData("://example.com")]
    [InlineData("tcp:/example.com")]
    [InlineData("tcp://user@example.com")]
    [InlineData("http://example.com/path")]
    [InlineData("http://example.com?query=1")]
    [InlineData("http://example.com#fragment")]
    [InlineData("example.com\n")]
    public void IsValid_MalformedEndpoint_ShouldReturnError(string endpoint)
    {
        Assert.NotNull(_attribute.GetValidationResult(endpoint, new ValidationContext(new object())));
    }

    /// <summary>
    /// 限制域名标签及总长度，避免格式通过后在连接阶段因地址长度失败。
    /// </summary>
    [Fact]
    public void IsValid_DomainLengthLimits_ShouldBeEnforced()
    {
        var label = new string('a', 63);
        Assert.Null(_attribute.GetValidationResult($"{label}.example.com", new ValidationContext(new object())));
        Assert.NotNull(_attribute.GetValidationResult($"a{label}.example.com", new ValidationContext(new object())));
        Assert.NotNull(_attribute.GetValidationResult(string.Join('.', Enumerable.Repeat(label, 4)), new ValidationContext(new object())));
    }

    #endregion
}
