using System.Security.Cryptography;

using Xunit;

namespace TUtility.Test;

/// <summary>验证字符串认证加密的随机性、用途隔离及损坏输入拒绝行为。</summary>
public sealed class AesGcmProtectorTests
{
    /// <summary>空值、中文与普通凭据都能由持有相同密钥的新实例恢复，调用方修改密钥数组不会影响已创建的保护器。</summary>
    [Theory]
    [InlineData("")]
    [InlineData("现场密码🔑")]
    [InlineData("SensitivePassword123!")]
    public void Protect_RoundTripsAcrossInstances(string plainText)
    {
        var key = RandomNumberGenerator.GetBytes(AesGcmProtector.KeySize);
        var first = new AesGcmProtector(key, "credentials");
        var second = new AesGcmProtector(key, "credentials");
        RandomNumberGenerator.Fill(key);

        var ciphertext = first.Protect(plainText);

        Assert.Equal(plainText, second.Unprotect(ciphertext));
        Assert.NotEqual(ciphertext, first.Protect(plainText));
    }

    /// <summary>格式、随机数、标签或密文本体被修改时均不能返回明文。</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(13)]
    [InlineData(29)]
    public void Unprotect_RejectsTampering(int position)
    {
        var protector = new AesGcmProtector(RandomNumberGenerator.GetBytes(AesGcmProtector.KeySize), "credentials");
        var payload = Convert.FromBase64String(protector.Protect("test-password"));
        payload[position] ^= 1;

        Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(Convert.ToBase64String(payload)));
    }

    /// <summary>不同安装密钥或不同用途不能解密同一份凭据。</summary>
    [Fact]
    public void Unprotect_RejectsDifferentKeyOrPurpose()
    {
        var key = RandomNumberGenerator.GetBytes(AesGcmProtector.KeySize);
        var ciphertext = new AesGcmProtector(key, "credentials").Protect("test-password");

        Assert.ThrowsAny<CryptographicException>(() => new AesGcmProtector(key, "session").Unprotect(ciphertext));
        Assert.ThrowsAny<CryptographicException>(() => new AesGcmProtector(RandomNumberGenerator.GetBytes(AesGcmProtector.KeySize), "credentials").Unprotect(ciphertext));
    }

    /// <summary>非法编码及截断载荷统一作为密文损坏拒绝。</summary>
    [Theory]
    [InlineData("")]
    [InlineData("invalid-ciphertext")]
    [InlineData("AQID")]
    public void Unprotect_RejectsInvalidPayload(string ciphertext)
    {
        var protector = new AesGcmProtector(RandomNumberGenerator.GetBytes(AesGcmProtector.KeySize), "credentials");

        Assert.ThrowsAny<CryptographicException>(() => protector.Unprotect(ciphertext));
    }
}
