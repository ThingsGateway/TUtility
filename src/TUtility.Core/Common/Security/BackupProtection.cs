using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace TUtility;

/// <summary>
/// 使用口令派生的独立密钥，以分块认证加密格式保护文件备份。
/// </summary>
public static class BackupProtection
{
    /// <summary>
    /// 第二版分块认证备份格式的固定文件头。
    /// </summary>
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("TUtility-BackupProtection");

    /// <summary>
    /// PBKDF2 随机盐长度。
    /// </summary>
    private const int SaltSize = 16;

    /// <summary>
    /// AES-GCM 基础 nonce 长度，每条记录会从它派生唯一 nonce。
    /// </summary>
    private const int NonceSize = 12;

    /// <summary>
    /// AES-GCM 认证标签长度。
    /// </summary>
    private const int TagSize = 16;

    /// <summary>
    /// AES-256 密钥长度。
    /// </summary>
    private const int KeySize = 32;

    /// <summary>
    /// 口令派生密钥使用的 PBKDF2 迭代次数。
    /// </summary>
    private const int Iterations = 210_000;

    /// <summary>
    /// 当前格式写入的明文分块大小，使加解密峰值内存保持在数 MB 内。
    /// </summary>
    public const int ChunkSize = 1024 * 1024;

    /// <summary>
    /// 解密端允许的最小分块，避免恶意文件制造过多认证记录。
    /// </summary>
    private const int MinChunkSize = 64 * 1024;

    /// <summary>
    /// 解密端允许的最大分块，确保文件头不能诱导超大内存分配。
    /// </summary>
    private const int MaxChunkSize = 4 * 1024 * 1024;

    /// <summary>
    /// 文件头包含格式标识、盐、基础 nonce、分块大小和原始文件长度。
    /// </summary>
    private static readonly int HeaderSize = Magic.Length + SaltSize + NonceSize + sizeof(int) + sizeof(long);

    /// <summary>
    /// 每条记录的附加认证数据由完整文件头、记录类型、序号和长度组成。
    /// </summary>
    private static readonly int RecordAadSize = HeaderSize + sizeof(byte) + sizeof(long) + sizeof(long);

    /// <summary>
    /// 普通数据块记录类型。
    /// </summary>
    private const byte ChunkRecordType = 1;

    /// <summary>
    /// 结束记录类型，用于认证总块数和总明文长度并阻止截断攻击。
    /// </summary>
    private const byte CompletionRecordType = 2;

    /// <summary>
    /// 将源文件逐块加密为带格式标识、随机盐、基础 nonce、分块标签和结束标签的备份文件。
    /// </summary>
    public static async Task EncryptFileAsync(string sourcePath, string targetPath, string password, CancellationToken cancellationToken)
    {
        ValidatePassword(password);
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var baseNonce = RandomNumberGenerator.GetBytes(NonceSize);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        var plainText = new byte[ChunkSize];
        var cipherText = new byte[ChunkSize];
        var nonce = new byte[NonceSize];
        var tag = new byte[TagSize];
        var metadata = new byte[sizeof(long) * 2];
        var targetCreated = false;
        try
        {
            using var source = new FileStream(
               sourcePath,
               FileMode.Open,
               FileAccess.Read,
               FileShare.Read,
               81920,
               FileOptions.Asynchronous | FileOptions.SequentialScan);
            var header = CreateHeader(salt, baseNonce, source.Length);
            var aad = new byte[RecordAadSize];
            using var target = new FileStream(
               targetPath,
               FileMode.CreateNew,
               FileAccess.Write,
               FileShare.None,
               81920,
               FileOptions.Asynchronous | FileOptions.SequentialScan);
            targetCreated = true;
            await target.WriteAsync(header, cancellationToken).ConfigureAwait(false);

            using var aes = new AesGcm(key, TagSize);
            long chunkIndex = 0;
            long totalPlaintextBytes = 0;
            while (true)
            {
                var read = await ReadChunkAsync(source, plainText, cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                FillNonce(nonce, baseNonce, chunkIndex);
                FillRecordAad(aad, header, ChunkRecordType, chunkIndex, read);
                aes.Encrypt(nonce, plainText.AsSpan(0, read), cipherText.AsSpan(0, read), tag, aad);

                BinaryPrimitives.WriteInt32LittleEndian(metadata.AsSpan(0, sizeof(int)), read);
                await target.WriteAsync(metadata.AsMemory(0, sizeof(int)), cancellationToken).ConfigureAwait(false);
                await target.WriteAsync(cipherText.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                await target.WriteAsync(tag, cancellationToken).ConfigureAwait(false);

                totalPlaintextBytes = checked(totalPlaintextBytes + read);
                chunkIndex = checked(chunkIndex + 1);
            }

            if (totalPlaintextBytes != source.Length)
            {
                throw new IOException("SCADA identity database changed while the backup was being created.");
            }

            BinaryPrimitives.WriteInt32LittleEndian(metadata.AsSpan(0, sizeof(int)), 0);
            await target.WriteAsync(metadata.AsMemory(0, sizeof(int)), cancellationToken).ConfigureAwait(false);
            BinaryPrimitives.WriteInt64LittleEndian(metadata.AsSpan(0, sizeof(long)), chunkIndex);
            BinaryPrimitives.WriteInt64LittleEndian(metadata.AsSpan(sizeof(long), sizeof(long)), totalPlaintextBytes);
            await target.WriteAsync(metadata, cancellationToken).ConfigureAwait(false);

            FillNonce(nonce, baseNonce, chunkIndex);
            FillRecordAad(aad, header, CompletionRecordType, chunkIndex, totalPlaintextBytes);
            aes.Encrypt(nonce, ReadOnlySpan<byte>.Empty, Span<byte>.Empty, tag, aad);
            await target.WriteAsync(tag, cancellationToken).ConfigureAwait(false);
            await target.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            if (targetCreated)
            {
                TryDeleteFile(targetPath);
            }

            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(plainText);
            CryptographicOperations.ZeroMemory(cipherText);
            CryptographicOperations.ZeroMemory(nonce);
            CryptographicOperations.ZeroMemory(tag);
            CryptographicOperations.ZeroMemory(metadata);
        }
    }

    /// <summary>
    /// 验证第二版分块格式并逐块解密文件，口令错误、截断、重排或内容篡改都会拒绝且删除不完整输出。
    /// </summary>
    public static async Task DecryptFileAsync(
        string sourcePath,
        string targetPath,
        string password,
        CancellationToken cancellationToken,
        long maxPlaintextBytes = long.MaxValue)
    {
        ValidatePassword(password);
        ArgumentOutOfRangeException.ThrowIfNegative(maxPlaintextBytes);

        var header = new byte[HeaderSize];
        byte[]? key = null;
        byte[]? plainText = null;
        byte[]? cipherText = null;
        byte[]? nonce = null;
        byte[]? tag = null;
        byte[]? metadata = null;
        var targetCreated = false;
        try
        {
            using var source = new FileStream(
               sourcePath,
               FileMode.Open,
               FileAccess.Read,
               FileShare.Read,
               81920,
               FileOptions.Asynchronous | FileOptions.SequentialScan);
            await ReadExactlyAsync(source, header, cancellationToken).ConfigureAwait(false);
            ValidateHeader(header, maxPlaintextBytes, out var chunkSize, out var originalLength);

            var saltOffset = Magic.Length;
            var nonceOffset = saltOffset + SaltSize;
            var salt = header.AsSpan(saltOffset, SaltSize).ToArray();
            var baseNonce = header.AsSpan(nonceOffset, NonceSize).ToArray();
            key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
            CryptographicOperations.ZeroMemory(salt);

            plainText = new byte[chunkSize];
            cipherText = new byte[chunkSize];
            nonce = new byte[NonceSize];
            tag = new byte[TagSize];
            metadata = new byte[sizeof(long) * 2];
            var aad = new byte[RecordAadSize];
            using var target = new FileStream(
               targetPath,
               FileMode.CreateNew,
               FileAccess.Write,
               FileShare.None,
               81920,
               FileOptions.Asynchronous | FileOptions.SequentialScan);
            targetCreated = true;

            using var aes = new AesGcm(key, TagSize);
            long chunkIndex = 0;
            long totalPlaintextBytes = 0;
            while (true)
            {
                await ReadExactlyAsync(source, metadata.AsMemory(0, sizeof(int)), cancellationToken).ConfigureAwait(false);
                var encryptedLength = BinaryPrimitives.ReadInt32LittleEndian(metadata.AsSpan(0, sizeof(int)));
                if (encryptedLength == 0)
                {
                    await ReadExactlyAsync(source, metadata, cancellationToken).ConfigureAwait(false);
                    var declaredChunkCount = BinaryPrimitives.ReadInt64LittleEndian(metadata.AsSpan(0, sizeof(long)));
                    var declaredPlaintextBytes = BinaryPrimitives.ReadInt64LittleEndian(metadata.AsSpan(sizeof(long), sizeof(long)));
                    await ReadExactlyAsync(source, tag, cancellationToken).ConfigureAwait(false);
                    if (declaredChunkCount != chunkIndex ||
                        declaredPlaintextBytes != totalPlaintextBytes ||
                        declaredPlaintextBytes != originalLength)
                    {
                        throw new InvalidOperationException("SCADA identity backup completion metadata is invalid.");
                    }

                    FillNonce(nonce, baseNonce, chunkIndex);
                    FillRecordAad(aad, header, CompletionRecordType, chunkIndex, totalPlaintextBytes);
                    aes.Decrypt(nonce, ReadOnlySpan<byte>.Empty, tag, Span<byte>.Empty, aad);
                    if (await source.ReadAsync(metadata.AsMemory(0, 1), cancellationToken).ConfigureAwait(false) != 0)
                    {
                        throw new InvalidOperationException("SCADA identity backup contains trailing data.");
                    }

                    await target.FlushAsync(cancellationToken).ConfigureAwait(false);
                    return;
                }

                var remainingBytes = originalLength - totalPlaintextBytes;
                var expectedLength = remainingBytes <= 0 ? 0 : (int)Math.Min(chunkSize, remainingBytes);
                if (encryptedLength != expectedLength)
                {
                    throw new InvalidOperationException("SCADA identity backup chunk length is invalid.");
                }

                await ReadExactlyAsync(source, cipherText.AsMemory(0, encryptedLength), cancellationToken).ConfigureAwait(false);
                await ReadExactlyAsync(source, tag, cancellationToken).ConfigureAwait(false);
                FillNonce(nonce, baseNonce, chunkIndex);
                FillRecordAad(aad, header, ChunkRecordType, chunkIndex, encryptedLength);
                aes.Decrypt(nonce, cipherText.AsSpan(0, encryptedLength), tag, plainText.AsSpan(0, encryptedLength), aad);
                await target.WriteAsync(plainText.AsMemory(0, encryptedLength), cancellationToken).ConfigureAwait(false);
                CryptographicOperations.ZeroMemory(plainText.AsSpan(0, encryptedLength));

                totalPlaintextBytes = checked(totalPlaintextBytes + encryptedLength);
                chunkIndex = checked(chunkIndex + 1);
            }
        }
        catch (CryptographicException ex)
        {
            if (targetCreated)
            {
                TryDeleteFile(targetPath);
            }

            throw new UnauthorizedAccessException("SCADA identity backup password is invalid or the backup was modified.", ex);
        }
        catch
        {
            if (targetCreated)
            {
                TryDeleteFile(targetPath);
            }

            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(header);
            ZeroMemory(key);
            ZeroMemory(plainText);
            ZeroMemory(cipherText);
            ZeroMemory(nonce);
            ZeroMemory(tag);
            ZeroMemory(metadata);
        }
    }

    /// <summary>
    /// 创建并序列化第二版固定文件头，原始长度会参与每条记录的认证。
    /// </summary>
    private static byte[] CreateHeader(byte[] salt, byte[] baseNonce, long originalLength)
    {
        var header = new byte[HeaderSize];
        var offset = 0;
        Magic.CopyTo(header, offset);
        offset += Magic.Length;
        salt.CopyTo(header, offset);
        offset += SaltSize;
        baseNonce.CopyTo(header, offset);
        offset += NonceSize;
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(offset, sizeof(int)), ChunkSize);
        offset += sizeof(int);
        BinaryPrimitives.WriteInt64LittleEndian(header.AsSpan(offset, sizeof(long)), originalLength);
        return header;
    }

    /// <summary>
    /// 校验格式标识、分块边界和声明长度，确保解密前的内存与磁盘占用有界。
    /// </summary>
    private static void ValidateHeader(byte[] header, long maxPlaintextBytes, out int chunkSize, out long originalLength)
    {
        if (!header.AsSpan(0, Magic.Length).SequenceEqual(Magic))
        {
            throw new InvalidOperationException("SCADA identity backup format is invalid or unsupported.");
        }

        var chunkSizeOffset = Magic.Length + SaltSize + NonceSize;
        chunkSize = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(chunkSizeOffset, sizeof(int)));
        originalLength = BinaryPrimitives.ReadInt64LittleEndian(header.AsSpan(chunkSizeOffset + sizeof(int), sizeof(long)));
        if (chunkSize is < MinChunkSize or > MaxChunkSize || originalLength < 0 || originalLength > maxPlaintextBytes)
        {
            throw new InvalidOperationException("SCADA identity backup header contains an unsafe chunk size or file length.");
        }
    }

    /// <summary>
    /// 从基础 nonce 和单调递增记录序号派生当前记录 nonce，保证同一备份密钥下不重复。
    /// </summary>
    private static void FillNonce(byte[] nonce, byte[] baseNonce, long recordIndex)
    {
        if (recordIndex < 0)
        {
            throw new InvalidOperationException("SCADA identity backup record index is invalid.");
        }

        baseNonce.CopyTo(nonce, 0);
        var suffix = BinaryPrimitives.ReadUInt64BigEndian(baseNonce.AsSpan(NonceSize - sizeof(ulong), sizeof(ulong)));
        BinaryPrimitives.WriteUInt64BigEndian(
            nonce.AsSpan(NonceSize - sizeof(ulong), sizeof(ulong)),
            suffix ^ (ulong)recordIndex);
    }

    /// <summary>
    /// 填充记录附加认证数据，把文件头、记录顺序和长度绑定到 AES-GCM 标签。
    /// </summary>
    private static void FillRecordAad(byte[] aad, byte[] header, byte recordType, long recordIndex, long valueLength)
    {
        header.CopyTo(aad, 0);
        var offset = HeaderSize;
        aad[offset++] = recordType;
        BinaryPrimitives.WriteInt64LittleEndian(aad.AsSpan(offset, sizeof(long)), recordIndex);
        offset += sizeof(long);
        BinaryPrimitives.WriteInt64LittleEndian(aad.AsSpan(offset, sizeof(long)), valueLength);
    }

    /// <summary>
    /// 尽量填满一个明文块，仅在文件结束时返回短块。
    /// </summary>
    private static async Task<int> ReadChunkAsync(Stream source, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await source.ReadAsync(buffer[total..], cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                break;
            }

            total += read;
        }

        return total;
    }

    /// <summary>
    /// 读取固定长度格式字段，遇到提前结束时转换为明确的备份截断错误。
    /// </summary>
    private static async Task ReadExactlyAsync(Stream source, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var read = await source.ReadAsync(buffer[total..], cancellationToken).ConfigureAwait(false);
            if (read == 0)
            {
                throw new InvalidOperationException("SCADA identity backup is truncated.");
            }

            total += read;
        }
    }

    /// <summary>
    /// 清零可能为空的敏感缓冲区。
    /// </summary>
    private static void ZeroMemory(byte[]? buffer)
    {
        if (buffer != null)
        {
            CryptographicOperations.ZeroMemory(buffer);
        }
    }

    /// <summary>
    /// 删除失败操作留下的部分文件，清理异常不会覆盖原始加解密错误。
    /// </summary>
    private static void TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    /// <summary>
    /// 拒绝缺少保护口令的文件备份操作。
    /// </summary>
    private static void ValidatePassword(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            throw new UnauthorizedAccessException("Project administrator password is required for identity backup protection.");
        }
    }
}
