using System.Reflection;
using Xunit;

namespace TUtility.Test.CommonTest;

public class RC4Tests
{
    #region Encrypt

    [Fact]
    public void Encrypt_EmptyData_ShouldReturnEmpty()
    {
        var result = InvokeEncrypt([], "password"u8.ToArray());
        Assert.Empty(result);
    }

    [Fact]
    public void Encrypt_NullData_ShouldReturnEmpty()
    {
        var result = InvokeEncrypt(null!, "password"u8.ToArray());
        Assert.Empty(result);
    }

    [Fact]
    public void Encrypt_EmptyPassword_ShouldReturnOriginalData()
    {
        var data = "hello world"u8.ToArray();
        var result = InvokeEncrypt(data, []);
        Assert.Equal(data, result);
    }

    [Fact]
    public void Encrypt_NullPassword_ShouldReturnOriginalData()
    {
        var data = "hello world"u8.ToArray();
        var result = InvokeEncrypt(data, null!);
        Assert.Equal(data, result);
    }

    [Fact]
    public void Encrypt_WithPassword_ShouldReturnDifferentData()
    {
        var data = "hello world"u8.ToArray();
        var password = "secret"u8.ToArray();
        var result = InvokeEncrypt(data, password);
        Assert.NotEqual(data, result);
        Assert.Equal(data.Length, result.Length);
    }

    [Fact]
    public void Encrypt_SameDataAndPassword_ShouldReturnSameResult()
    {
        var data = "hello world"u8.ToArray();
        var password = "secret"u8.ToArray();
        var result1 = InvokeEncrypt(data, password);
        var result2 = InvokeEncrypt(data, password);
        Assert.Equal(result1, result2);
    }

    [Fact]
    public void Encrypt_DifferentPassword_ShouldReturnDifferentResult()
    {
        var data = "hello world"u8.ToArray();
        var result1 = InvokeEncrypt(data, "password1"u8.ToArray());
        var result2 = InvokeEncrypt(data, "password2"u8.ToArray());
        Assert.NotEqual(result1, result2);
    }

    [Fact]
    public void EncryptDecrypt_RoundTrip_ShouldReturnOriginal()
    {
        var data = "hello world"u8.ToArray();
        var password = "secret"u8.ToArray();
        var encrypted = InvokeEncrypt(data, password);
        var decrypted = InvokeEncrypt(encrypted, password);
        Assert.Equal(data, decrypted);
    }

    [Fact]
    public void EncryptDecrypt_MultipleRoundTrips_ShouldReturnOriginal()
    {
        var testCases = new[]
        {
            "short",
            "medium length string for testing",
            new string('x', 1000),
            "中文测试数据",
            "!@#$%^&*()_+-=[]{}|;':\",./<>?"
        };

        foreach (var testCase in testCases)
        {
            var data = System.Text.Encoding.UTF8.GetBytes(testCase);
            var password = "testpassword"u8.ToArray();
            var encrypted = InvokeEncrypt(data, password);
            var decrypted = InvokeEncrypt(encrypted, password);
            Assert.Equal(data, decrypted);
        }
    }

    #endregion

    #region Helper

    private static byte[] InvokeEncrypt(byte[] data, byte[] password)
    {
        var assembly = typeof(Runtime).Assembly;
        var rc4Type = assembly.GetType("TUtility.RC4");
        Assert.NotNull(rc4Type);
        var method = rc4Type.GetMethod("Encrypt", BindingFlags.Public | BindingFlags.Static);
        Assert.NotNull(method);
        return (byte[])method.Invoke(null, [data, password])!;
    }

    #endregion
}
