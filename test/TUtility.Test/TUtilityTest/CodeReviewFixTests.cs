using System.Security.Cryptography;

using Xunit;

namespace TUtility.Test.CommonTest;

public class CodeReviewFixTests
{
    #region S1: RSAHelper thread-safe SHA signing

    [Fact]
    public void RSAHelper_SignSha256_ShouldBeThreadSafe()
    {
        var keys = RSAHelper.GenerateKey(2048);
        var data = "thread-safety-test"u8.ToArray();
        var errors = 0;

        Parallel.For(0, 20, i =>
        {
            try
            {
                var sig = RSAHelper.SignSha256(data, keys[0]);
                Assert.True(RSAHelper.VerifySha256(data, keys[1], sig));
            }
            catch
            {
                Interlocked.Increment(ref errors);
            }
        });

        Assert.Equal(0, errors);
    }

    [Fact]
    public void RSAHelper_SignSha384_ShouldBeThreadSafe()
    {
        var keys = RSAHelper.GenerateKey(2048);
        var data = "thread-safety-test-384"u8.ToArray();

        Parallel.For(0, 20, i =>
        {
            var sig = RSAHelper.SignSha384(data, keys[0]);
            Assert.True(RSAHelper.VerifySha384(data, keys[1], sig));
        });
    }

    [Fact]
    public void RSAHelper_SignSha512_ShouldBeThreadSafe()
    {
        var keys = RSAHelper.GenerateKey(2048);
        var data = "thread-safety-test-512"u8.ToArray();

        Parallel.For(0, 20, i =>
        {
            var sig = RSAHelper.SignSha512(data, keys[0]);
            Assert.True(RSAHelper.VerifySha512(data, keys[1], sig));
        });
    }

    [Fact]
    public void RSAHelper_SignVerifySha256_RoundTrip()
    {
        var keys = RSAHelper.GenerateKey(2048);
        var data = "hello world"u8.ToArray();
        var signature = RSAHelper.SignSha256(data, keys[0]);
        Assert.True(RSAHelper.VerifySha256(data, keys[1], signature));
        Assert.False(RSAHelper.VerifySha256("tampered"u8.ToArray(), keys[1], signature));
    }

    #endregion





    #region S5: JwtBuilder timing-attack resistant comparison

    [Fact]
    public void JwtBuilder_TryDecode_ValidToken_ShouldReturnTrue()
    {
        var builder = new JwtBuilder { Subject = "user123", Secret = "test-secret-key" };
        var payload = new { name = "test" };
        var token = builder.Encode(payload);

        var decoder = new JwtBuilder { Secret = "test-secret-key" };
        Assert.True(decoder.TryDecode(token, out var msg));
        Assert.Null(msg);
    }

    [Fact]
    public void JwtBuilder_TryDecode_WrongSecret_ShouldReturnFalse()
    {
        var builder = new JwtBuilder { Subject = "user123", Secret = "correct-secret" };
        var payload = new { name = "test" };
        var token = builder.Encode(payload);

        var decoder = new JwtBuilder { Secret = "wrong-secret" };
        Assert.False(decoder.TryDecode(token, out _));
    }

    [Fact]
    public void JwtBuilder_TryDecode_TamperedSignature_ShouldReturnFalse()
    {
        var builder = new JwtBuilder { Subject = "user123", Secret = "test-secret" };
        var payload = new { name = "test" };
        var token = builder.Encode(payload);

        var parts = token.Split('.');
        var tamperedToken = $"{parts[0]}.{parts[1]}.{Convert.ToBase64String(Guid.NewGuid().ToByteArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_')}";

        var decoder = new JwtBuilder { Secret = "test-secret" };
        Assert.False(decoder.TryDecode(tamperedToken, out _));
    }

    #endregion

    #region S6: SecurityHelper non-deterministic IV

    [Fact]
    public void SecurityHelper_SymmetricEncryptDecrypt_ShouldRoundTrip()
    {
        using var aes = Aes.Create();
        var data = "test-encryption-data"u8.ToArray();
        var pass = "password123"u8.ToArray();

        var encrypted = aes.Encrypt(data, pass);
        Assert.NotEqual(data, encrypted);

        using var aes2 = Aes.Create();
        var decrypted = aes2.Decrypt(encrypted, pass);
        Assert.Equal(data, decrypted);
    }

    [Fact]
    public void SecurityHelper_KeyAndIV_ShouldBeDifferent()
    {
        using var aes = Aes.Create();
        var data = "test-data"u8.ToArray();
        var pass = "test-password"u8.ToArray();

        aes.Encrypt(data, pass);

        Assert.NotEqual(aes.Key, aes.IV);
    }

    [Fact]
    public void SecurityHelper_SameDataSamePassword_ProducesDeterministicCiphertext()
    {
        using var aes1 = Aes.Create();
        using var aes2 = Aes.Create();
        var data = "same-data"u8.ToArray();
        var pass = "same-password"u8.ToArray();

        var encrypted1 = aes1.Encrypt(data, pass);
        var encrypted2 = aes2.Encrypt(data, pass);

        Assert.Equal(encrypted1, encrypted2);
    }

    #endregion

    #region P1: Cron.GetNext performance

    [Fact]
    public void Cron_GetNext_EverySecond_ShouldReturnNextSecond()
    {
        var cron = new Cron("* * * * * *");
        var time = new DateTime(2024, 6, 15, 12, 0, 0);
        var next = cron.GetNext(time);
        Assert.Equal(new DateTime(2024, 6, 15, 12, 0, 1), next);
    }

    [Fact]
    public void Cron_GetNext_SpecificHour_ShouldReturnNextOccurrence()
    {
        var cron = new Cron("0 0 12 * * *");
        var time = new DateTime(2024, 6, 15, 10, 0, 0);
        var next = cron.GetNext(time);
        Assert.Equal(new DateTime(2024, 6, 15, 12, 0, 0), next);
    }

    [Fact]
    public void Cron_GetNext_AfterSpecificHour_ShouldReturnNextDay()
    {
        var cron = new Cron("0 0 12 * * *");
        var time = new DateTime(2024, 6, 15, 14, 0, 0);
        var next = cron.GetNext(time);
        Assert.Equal(new DateTime(2024, 6, 16, 12, 0, 0), next);
    }

    [Fact]
    public void Cron_GetNext_SpecificDayOfMonth_ShouldReturnNextOccurrence()
    {
        var cron = new Cron("0 0 0 15 * *");
        var time = new DateTime(2024, 6, 10, 0, 0, 0);
        var next = cron.GetNext(time);
        Assert.Equal(new DateTime(2024, 6, 15, 0, 0, 0), next);
    }

    [Fact]
    public void Cron_GetNext_YearlyExpression_ShouldBeFast()
    {
        var cron = new Cron("0 0 0 1 1 *");
        var time = new DateTime(2024, 6, 15, 0, 0, 0);
        var sw = TUtility.ValueStopwatch.StartNew();
        var next = cron.GetNext(time);
        var swElapsed = sw.GetElapsedTime();

        Assert.True((long)swElapsed.TotalMilliseconds < 1000, $"GetNext took {(long)swElapsed.TotalMilliseconds}ms, expected < 1000ms");
        Assert.Equal(new DateTime(2025, 1, 1, 0, 0, 0), next);
    }

    [Fact]
    public void Cron_GetNext_WithMilliseconds_ShouldAlign()
    {
        var cron = new Cron("0 0 12 * * *");
        var time = new DateTime(2024, 6, 15, 12, 0, 0, 500);
        var next = cron.GetNext(time);
        Assert.Equal(new DateTime(2024, 6, 16, 12, 0, 0), next);
    }

    [Fact]
    public void Cron_GetNext_SpecificSecond_ShouldReturnNextOccurrence()
    {
        var cron = new Cron("30 * * * * *");
        var time = new DateTime(2024, 6, 15, 12, 0, 0);
        var next = cron.GetNext(time);
        Assert.Equal(new DateTime(2024, 6, 15, 12, 0, 30), next);
    }

    [Fact]
    public void Cron_GetNext_SpecificMinute_ShouldReturnNextOccurrence()
    {
        var cron = new Cron("0 30 * * * *");
        var time = new DateTime(2024, 6, 15, 12, 0, 0);
        var next = cron.GetNext(time);
        Assert.Equal(new DateTime(2024, 6, 15, 12, 30, 0), next);
    }

    [Fact]
    public void Cron_GetNext_StaticMethod_ShouldReturnEarliest()
    {
        var crons = new[] { "0 0 10 * * *", "0 0 12 * * *", "0 0 14 * * *" };
        var time = new DateTime(2024, 6, 15, 8, 0, 0);
        var next = Cron.GetNext(crons, time);
        Assert.Equal(new DateTime(2024, 6, 15, 10, 0, 0), next);
    }

    #endregion

    #region A5: Cron IsTime weekday calculation

    [Fact]
    public void Cron_IsTime_DayOfWeek_ShouldMatch()
    {
        var cron = new Cron("0 0 0 * * 1");
        var monday = new DateTime(2024, 1, 1, 0, 0, 0);
        Assert.True(cron.IsTime(monday));
        var tuesday = new DateTime(2024, 1, 2, 0, 0, 0);
        Assert.False(cron.IsTime(tuesday));
    }

    [Fact]
    public void Cron_IsTime_NthDayOfWeek_ShouldMatch()
    {
        var cron = new Cron("0 0 0 ? ? 1#2");
        var firstMonday = new DateTime(2024, 1, 1, 0, 0, 0);
        Assert.False(cron.IsTime(firstMonday));
        var secondMonday = new DateTime(2024, 1, 8, 0, 0, 0);
        Assert.True(cron.IsTime(secondMonday));
    }

    #endregion

    #region P4: MD5Helper uses Convert.ToHexString

    [Fact]
    public void MD5Helper_Encrypt_ShouldReturnCorrectHash()
    {
        var hash = MD5Helper.Encrypt("hello world", true);
        Assert.Equal("5EB63BBBE01EEED093CB22BB8F5ACDC3", hash);
    }

    [Fact]
    public void MD5Helper_Encrypt_Lowercase_ShouldReturnLowercaseHash()
    {
        var hash = MD5Helper.Encrypt("hello world", false);
        Assert.Equal("5eb63bbbe01eeed093cb22bb8f5acdc3", hash);
    }

    [Fact]
    public void MD5Helper_Encrypt_16Bit_ShouldReturn16CharHash()
    {
        var hash = MD5Helper.Encrypt("hello world", false, true);
        Assert.Equal(16, hash.Length);
    }

    [Fact]
    public void MD5Helper_Compare_SameInput_ShouldReturnTrue()
    {
        Assert.True(MD5Helper.Compare("hello world", MD5Helper.Encrypt("hello world")));
    }

    [Fact]
    public void MD5Helper_Compare_DifferentInput_ShouldReturnFalse()
    {
        Assert.False(MD5Helper.Compare("hello world", MD5Helper.Encrypt("hello world!")));
    }

    #endregion

    #region Q2: NullableDictionary improved exception handling

    [Fact]
    public void NullableDictionary_MissingKey_ShouldReturnDefault()
    {
        var dict = new NullableDictionary<string, int>();
        Assert.Equal(0, dict["nonexistent"]);
    }

    [Fact]
    public void NullableDictionary_SetAndGet_ShouldWork()
    {
        var dict = new NullableDictionary<string, int>();
        dict["key"] = 42;
        Assert.Equal(42, dict["key"]);
    }

    [Fact]
    public void NullableDictionary_Overwrite_ShouldWork()
    {
        var dict = new NullableDictionary<string, int>();
        dict["key"] = 1;
        dict["key"] = 2;
        Assert.Equal(2, dict["key"]);
    }

    #endregion

    #region Q4: SmartTriggerScheduler exception handling

    [Fact]
    public async Task SmartTriggerScheduler_ShouldContinueAfterException()
    {
        var callCount = 0;
        var firstCall = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var retry = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var scheduler = new SmartTriggerScheduler(_ =>
        {
            if (Interlocked.Increment(ref callCount) == 1)
            {
                firstCall.SetResult();
                return Task.FromException(new InvalidOperationException("test exception"));
            }
            retry.TrySetResult();
            return Task.CompletedTask;
        }, TimeSpan.FromMilliseconds(50));

        var token = TestContext.Current.CancellationToken;
        scheduler.Trigger(token);
        await firstCall.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
        scheduler.Trigger(token);
        await retry.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
        Assert.Equal(2, Volatile.Read(ref callCount));
    }

    [Fact]
    public async Task SmartTriggerScheduler_ShouldHandleCancellation()
    {
        using var cts = new CancellationTokenSource(100);
        var scheduler = new SmartTriggerScheduler(async ct =>
        {
            await Task.Delay(1000, ct);
        }, TimeSpan.FromMilliseconds(50));

        scheduler.Trigger(cts.Token);
        await Task.Delay(200, TestContext.Current.CancellationToken);
    }

    #endregion

    #region P5: ObjectPool ConcurrentStack

    [Fact]
    public void ObjectPool_ConcurrentGetPut_ShouldBeThreadSafe()
    {
        var pool = new ObjectPool<TestClass>(true);
        var items = new System.Collections.Concurrent.ConcurrentBag<TestClass>();

        Parallel.For(0, 100, i =>
        {
            var item = pool.TryGet();
            if (item != null)
            {
                items.Add(item);
                pool.TryPut(item);
            }
        });
    }

    private class TestClass { }

    #endregion

    #region S6: SecurityHelper symmetric encrypt/decrypt with different modes

    [Fact]
    public void SecurityHelper_AesEncryptDecrypt_ECB_ShouldRoundTrip()
    {
        using var aes = Aes.Create();
        var data = "ecb-mode-test"u8.ToArray();
        var pass = "ecbpassword"u8.ToArray();

        var encrypted = aes.Encrypt(data, pass, CipherMode.ECB);
        using var aes2 = Aes.Create();
        var decrypted = aes2.Decrypt(encrypted, pass, CipherMode.ECB);
        Assert.Equal(data, decrypted);
    }

    #endregion
}
