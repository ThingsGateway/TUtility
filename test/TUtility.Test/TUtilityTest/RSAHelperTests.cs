using System.Security.Cryptography;

using Xunit;

namespace TUtility.Test.CommonTest;

public class RSAHelperTests
{
    #region GenerateKey

    [Fact]
    public void GenerateKey_DefaultKeySize_ShouldReturnTwoKeys()
    {
        var keys = RSAHelper.GenerateKey();
        Assert.Equal(2, keys.Length);
        Assert.False(string.IsNullOrEmpty(keys[0]));
        Assert.False(string.IsNullOrEmpty(keys[1]));
    }

    [Fact]
    public void GenerateKey_PrivateKeyShouldBeLongerThanPublicKey()
    {
        var keys = RSAHelper.GenerateKey(2048);
        Assert.True(keys[0].Length > keys[1].Length);
    }

    [Fact]
    public void GenerateKey_WithCustomKeySize_ShouldWork()
    {
        var keys = RSAHelper.GenerateKey(1024);
        Assert.Equal(2, keys.Length);
    }

    #endregion

    #region GenerateParameters

    [Fact]
    public void GenerateParameters_DefaultKeySize_ShouldReturnTwoKeys()
    {
        var keys = RSAHelper.GenerateParameters();
        Assert.Equal(2, keys.Length);
        Assert.False(string.IsNullOrEmpty(keys[0]));
        Assert.False(string.IsNullOrEmpty(keys[1]));
    }

    [Fact]
    public void GenerateParameters_PrivateKeyShouldBeLongerThanPublicKey()
    {
        var keys = RSAHelper.GenerateParameters(2048);
        Assert.True(keys[0].Length > keys[1].Length);
    }

    #endregion

    #region WriteParameters / ReadParameters

    [Fact]
    public void WriteReadParameters_PublicKey_ShouldRoundTrip()
    {
        using var rsa = RSA.Create(2048);
        var parameters = rsa.ExportParameters(false);
        var written = RSAHelper.WriteParameters(parameters);
        var read = RSAHelper.ReadParameters(written);

        Assert.Equal(parameters.Modulus, read.Modulus);
        Assert.Equal(parameters.Exponent, read.Exponent);
    }

    [Fact]
    public void WriteReadParameters_PrivateKey_ShouldRoundTrip()
    {
        using var rsa = RSA.Create(2048);
        var parameters = rsa.ExportParameters(true);
        var written = RSAHelper.WriteParameters(parameters);
        var read = RSAHelper.ReadParameters(written);

        Assert.Equal(parameters.Modulus, read.Modulus);
        Assert.Equal(parameters.Exponent, read.Exponent);
        Assert.Equal(parameters.D, read.D);
        Assert.Equal(parameters.P, read.P);
        Assert.Equal(parameters.Q, read.Q);
    }

    [Fact]
    public void WriteParameters_NullModulus_ShouldThrow()
    {
        var parameters = new RSAParameters();
        Assert.Throws<ArgumentNullException>(() => RSAHelper.WriteParameters(parameters));
    }

    #endregion

    #region Encrypt / Decrypt

    [Fact]
    public void EncryptDecrypt_WithPublicKey_ShouldWork()
    {
        var keys = RSAHelper.GenerateKey(2048);
        var data = "hello world"u8.ToArray();

        var encrypted = RSAHelper.Encrypt(data, keys[1], RSAEncryptionPadding.Pkcs1);
        var decrypted = RSAHelper.Decrypt(encrypted, keys[0], RSAEncryptionPadding.Pkcs1);
        Assert.Equal(data, decrypted);
    }

    [Fact]
    public void Encrypt_WithPrivateKey_ShouldWork()
    {
        var keys = RSAHelper.GenerateKey(2048);
        var data = "hello world"u8.ToArray();

        var encrypted = RSAHelper.Encrypt(data, keys[0], RSAEncryptionPadding.Pkcs1);
        Assert.NotNull(encrypted);
        Assert.NotEqual(data, encrypted);
    }

    [Fact]
    public void Encrypt_EmptyData_ShouldReturnEncrypted()
    {
        var keys = RSAHelper.GenerateKey(2048);
        var data = Array.Empty<byte>();

        var encrypted = RSAHelper.Encrypt(data, keys[1], RSAEncryptionPadding.Pkcs1);
        Assert.NotNull(encrypted);
    }

    #endregion

    #region Sign / Verify

    [Fact]
    public void SignVerify_Sha256_ShouldWork()
    {
        var keys = RSAHelper.GenerateKey(2048);
        var data = "hello world"u8.ToArray();

        var signature = RSAHelper.SignSha256(data, keys[0]);
        var result = RSAHelper.VerifySha256(data, keys[1], signature);

        Assert.True(result);
    }

    [Fact]
    public void SignVerify_Sha384_ShouldWork()
    {
        var keys = RSAHelper.GenerateKey(2048);
        var data = "hello world"u8.ToArray();

        var signature = RSAHelper.SignSha384(data, keys[0]);
        var result = RSAHelper.VerifySha384(data, keys[1], signature);

        Assert.True(result);
    }

    [Fact]
    public void SignVerify_Sha512_ShouldWork()
    {
        var keys = RSAHelper.GenerateKey(2048);
        var data = "hello world"u8.ToArray();

        var signature = RSAHelper.SignSha512(data, keys[0]);
        var result = RSAHelper.VerifySha512(data, keys[1], signature);

        Assert.True(result);
    }

    [Fact]
    public void Verify_TamperedData_ShouldReturnFalse()
    {
        var keys = RSAHelper.GenerateKey(2048);
        var data = "hello world"u8.ToArray();
        var tamperedData = "hello world!"u8.ToArray();

        var signature = RSAHelper.SignSha256(data, keys[0]);
        var result = RSAHelper.VerifySha256(tamperedData, keys[1], signature);

        Assert.False(result);
    }

    #endregion
}
