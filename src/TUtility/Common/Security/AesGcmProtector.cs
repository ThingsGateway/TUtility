using System.Security.Cryptography;
using System.Text;

namespace TUtility;

/// <summary>使用独立密钥和用途标识保护字符串，每次加密生成新的随机数并校验密文完整性。</summary>
public sealed class AesGcmProtector
{
    /// <summary>AES-256 密钥所需的字节数。</summary>
    public const int KeySize = 32;
    /// <summary>当前密文格式标识，解密只接受这一种格式。</summary>
    private const byte FormatVersion = 1;
    /// <summary>AES-GCM 随机数所需的字节数。</summary>
    private const int NonceSize = 12;
    /// <summary>完整性认证标签所需的字节数。</summary>
    private const int TagSize = 16;
    /// <summary>密文头包含格式标识、随机数和认证标签。</summary>
    private const int HeaderSize = 1 + NonceSize + TagSize;
    /// <summary>由调用方持久化的密钥副本，避免外部修改影响后续解密。</summary>
    private readonly byte[] _key;
    /// <summary>作为附加认证数据参与校验的用途标识。</summary>
    private readonly byte[] _purpose;

    /// <summary>绑定调用方拥有的独立密钥和非空用途标识，密钥的保存与恢复由调用方负责。</summary>
    public AesGcmProtector(byte[] key, string purpose)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        if (key.Length != KeySize) throw new ArgumentException("AES-GCM key must contain 32 bytes.", nameof(key));
        _key = key.ToArray();
        _purpose = Encoding.UTF8.GetBytes(purpose);
    }

    /// <summary>将字符串加密为包含格式标识、随机数和认证标签的 Base64 密文，空字符串同样受到保护。</summary>
    public string Protect(string plainText)
    {
        ArgumentNullException.ThrowIfNull(plainText);
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        try
        {
            var payload = new byte[HeaderSize + plainBytes.Length];
            payload[0] = FormatVersion;
            var nonce = payload.AsSpan(1, NonceSize);
            RandomNumberGenerator.Fill(nonce);
            using var aes = new AesGcm(_key, TagSize);
            aes.Encrypt(nonce, plainBytes, payload.AsSpan(HeaderSize), payload.AsSpan(1 + NonceSize, TagSize), _purpose);
            return Convert.ToBase64String(payload);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }

    /// <summary>验证密文格式、密钥和用途后恢复字符串；损坏密文与错误密钥均抛出加密异常。</summary>
    public string Unprotect(string protectedText)
    {
        ArgumentNullException.ThrowIfNull(protectedText);
        byte[] payload;
        try
        {
            payload = Convert.FromBase64String(protectedText);
        }
        catch (FormatException exception)
        {
            throw new CryptographicException("Ciphertext is not valid Base64 data.", exception);
        }
        if (payload.Length < HeaderSize || payload[0] != FormatVersion)
            throw new CryptographicException("Invalid ciphertext format.");

        var plainBytes = new byte[payload.Length - HeaderSize];
        try
        {
            using var aes = new AesGcm(_key, TagSize);
            aes.Decrypt(payload.AsSpan(1, NonceSize), payload.AsSpan(HeaderSize), payload.AsSpan(1 + NonceSize, TagSize), plainBytes, _purpose);
            return Encoding.UTF8.GetString(plainBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plainBytes);
        }
    }
}
