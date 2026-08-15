using System.Reflection;
using System.Text;
using System.Text.Json;

using TUtility.Json.Extension;
using TUtility.StringExtension;

using Xunit;

namespace TUtility.Test.CommonTest;

public class InfrastructureRegressionTests
{
    [Fact]
    public void ByteBlockHelper_WriteNormalString_EmptyString_ShouldReturnZero()
    {
        Span<byte> buffer = stackalloc byte[4];

        var written = buffer.WriteNormalString(string.Empty, Encoding.UTF8);

        Assert.Equal(0, written);
    }

    [Fact]
    public void ByteBlockHelper_WriteNormalString_SmallBuffer_ShouldThrow()
    {
        var buffer = new byte[1];

        Assert.Throws<ArgumentException>(() => buffer.AsSpan().WriteNormalString("你好", Encoding.UTF8));
    }

    [Fact]
    public void MemoryCache_Cleanup_ShouldApplyCapacityToPermanentItems()
    {
        using var cache = new MemoryCache { Capacity = 2 };
        cache.Set("a", 1, 0);
        Thread.Sleep(2);
        cache.Set("b", 2, 0);
        Thread.Sleep(2);
        cache.Set("c", 3, 0);

        InvokeCleanup(cache);

        Assert.True(cache.Count <= 2);
        Assert.True(cache.Keys.Count <= 2);
    }

    [Fact]
    public void MemoryCache_Cleanup_ShouldApplyCapacityWhenCountDriftsLow()
    {
        using var cache = new MemoryCache { Capacity = 2 };
        cache.Set("a", 1, 0);
        cache.Set("b", 2, 0);
        cache.Set("c", 3, 0);
        typeof(MemoryCache).GetField("_count", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(cache, 0);

        InvokeCleanup(cache);

        Assert.True(cache.Count <= 2);
        Assert.True(cache.Keys.Count <= 2);
    }

    [Fact]
    public void MemoryCache_Cleanup_ShouldRunWhenCountDriftsToZeroWithItems()
    {
        using var cache = new MemoryCache();
        cache.Set("expired", 1, 1);
        Thread.Sleep(1200);
        typeof(MemoryCache).GetField("_count", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(cache, 0);

        InvokeCleanup(cache);

        Assert.DoesNotContain("expired", cache.Keys);
    }

    [Fact]
    public void GenericMemoryCache_Cleanup_ShouldApplyCapacityToPermanentItems()
    {
        using var cache = new MemoryCache<string, int> { Capacity = 2 };
        cache.Set("a", 1, 0);
        Thread.Sleep(2);
        cache.Set("b", 2, 0);
        Thread.Sleep(2);
        cache.Set("c", 3, 0);

        InvokeCleanup(cache);

        Assert.True(cache.Count <= 2);
        Assert.True(cache.Keys.Count <= 2);
    }

    [Fact]
    public void GenericMemoryCache_Cleanup_ShouldApplyCapacityWhenCountDriftsLow()
    {
        using var cache = new MemoryCache<string, int> { Capacity = 2 };
        cache.Set("a", 1, 0);
        cache.Set("b", 2, 0);
        cache.Set("c", 3, 0);
        typeof(MemoryCache<string, int>).GetField("_count", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(cache, 0);

        InvokeCleanup(cache);

        Assert.True(cache.Count <= 2);
        Assert.True(cache.Keys.Count <= 2);
    }

    [Fact]
    public void TextFileReader_LastLogData_ShouldCacheByLineCount()
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllLines(file, Enumerable.Range(1, 5).Select(i => $"2024-01-01T00:00:0{i}\tInfo\ttest\tmessage-{i}"));

            var lastTwo = TextFileReader.LastLogData(file, TouchSocket.Core.LogLevel.Info, 2).Content!;
            var lastFour = TextFileReader.LastLogData(file, TouchSocket.Core.LogLevel.Info, 4).Content!;

            Assert.Equal(2, lastTwo.Length);
            Assert.Equal(4, lastFour.Length);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task TextFileLog_GetLogFile_ShouldReuseCurrentFileUntilItReachesLimit()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"tutility-log-{Guid.NewGuid():N}");
        var log = TextFileLog.Create(dir);
        log.MaxMegabytes = 1;
        try
        {
            var first = GetLogFile(log);
            File.WriteAllBytes(first, new byte[128]);

            var second = GetLogFile(log);
            Assert.Equal(first, second);

            File.WriteAllBytes(first, new byte[1024 * 1024 + 1]);
            var rotated = GetLogFile(log);

            Assert.NotEqual(first, rotated);
        }
        finally
        {
            await log.DisposeAsync();
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void ConvertHelper_LongNumericString_ShouldNotUseUnboundedStack()
    {
        var value = new string('1', 4000);

        var result = value.ToLong(-1);

        Assert.Equal(-1, result);
    }

    [Fact]
    public void ArrayHelper_ToHex_LargeInput_ShouldNotUseUnboundedStack()
    {
        var data = Enumerable.Range(0, 2048).Select(i => (byte)i).ToArray();

        var hex = data.AsSpan().ToHex();

        Assert.Equal(data.Length * 2, hex.Length);
        Assert.StartsWith("00010203", hex);
    }

    [Fact]
    public void ArrayHelper_ToHexString_ShouldFormatWithoutPerByteStringAllocation()
    {
        var data = new byte[] { 0, 1, 10, 255 };

        var hex = data.ToHexString('-');

        Assert.Equal("00-01-0A-FF", hex);
    }

    [Fact]
    public void SystemTextJson_GetOptions_ShouldReturnIsolatedInstances()
    {
        var options = SystemTextJsonService.GetOptions(false, false);
        options.PropertyNameCaseInsensitive = false;

        var next = SystemTextJsonService.GetOptions(false, false);

        Assert.NotSame(options, next);
        Assert.True(next.PropertyNameCaseInsensitive);
    }

    [Fact]
    public void SystemTextJson_AddDefaultResolver_ShouldIgnoreDuplicateContextTypes()
    {
        SystemTextJsonService.AddDefaultResolver(TestJsonSerializerContext.Default);
        var before = GetAddedResolverCount();

        SystemTextJsonService.AddDefaultResolver(TestJsonSerializerContext.Default);
        var after = GetAddedResolverCount();

        Assert.Equal(before, after);
    }

    [Fact]
    public void FilterLambda_ShouldNotMutateFieldValue()
    {
        var jsonValue = JsonSerializer.SerializeToElement(1);
        var filter = new ConditionalModel
        {
            FieldName = nameof(FilterItem.Id),
            FieldValue = jsonValue,
            ConditionalType = ConditionalType.Equal
        };

        var func = filter.GetFilterFunc<FilterItem>();

        Assert.IsType<JsonElement>(filter.FieldValue);
        Assert.True(func(new FilterItem { Id = 1 }));
    }

    [Fact]
    public void JwtBuilder_TryDecode_WrongSecret_ShouldNotApplyUntrustedClaims()
    {
        var token = new JwtBuilder { Subject = "trusted-user", Secret = "correct-secret" }.Encode(new { role = "admin" });
        var decoder = new JwtBuilder { Subject = "original", Secret = "wrong-secret" };

        var result = decoder.TryDecode(token, out _);

        Assert.False(result);
        Assert.Equal("original", decoder.Subject);
        Assert.Null(decoder["role"]);
    }

    [Fact]
    public void JwtBuilder_Encode_ShouldIncludeItems()
    {
        var builder = new JwtBuilder { Secret = "secret" };
        builder["role"] = "admin";

        var token = builder.Encode(new { name = "test" });
        var decoder = new JwtBuilder { Secret = "secret" };

        Assert.True(decoder.TryDecode(token, out _));
        Assert.Equal("admin", decoder["role"]);
    }

    private static void InvokeCleanup(object cache)
    {
        cache.GetType().GetMethod("RemoveNotAlive", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(cache, [null]);
    }

    private static string GetLogFile(TextFileLog log)
    {
        return (string)typeof(TextFileLog).GetMethod("GetLogFile", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(log, null)!;
    }

    private static int GetAddedResolverCount()
    {
        var value = typeof(SystemTextJsonService).GetField("_addedResolvers", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        return (int)value.GetType().GetProperty("Count")!.GetValue(value)!;
    }

    private sealed class FilterItem
    {
        public int Id { get; set; }
    }
}
