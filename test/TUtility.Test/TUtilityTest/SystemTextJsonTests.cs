using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;

using TUtility.Json.Extension;

using Xunit;

namespace TUtility.Test.CommonTest;

public class SystemTextJsonTests
{
    #region Serialize / Deserialize Roundtrip
    public SystemTextJsonTests()
    {
        SystemTextJsonService.AddDefaultResolver(TestJsonSerializerContext.Default);
    }
    [Fact]
    public void ToSystemTextJsonString_SimpleObject_ShouldSerialize()
    {
        var obj = new TestData { Id = 1, Name = "Test" };
        var json = obj.ToSystemTextJsonString();
        Assert.Contains("\"Id\"", json);
        Assert.Contains("\"Name\"", json);
        Assert.Contains("\"Test\"", json);
    }

    [Fact]
    public void FromSystemTextJsonString_ShouldDeserialize()
    {
        var json = """{"Id":1,"Name":"Test"}""";
        var result = json.FromSystemTextJsonString<TestData>();
        Assert.NotNull(result);
        Assert.Equal(1, result.Id);
        Assert.Equal("Test", result.Name);
    }

    [Fact]
    public void Roundtrip_ShouldPreserveData()
    {
        var obj = new TestData { Id = 42, Name = "Hello World" };
        var json = obj.ToSystemTextJsonString(indented: false, ignoreNull: false);
        var result = json.FromSystemTextJsonString<TestData>();
        Assert.NotNull(result);
        Assert.Equal(42, result.Id);
        Assert.Equal("Hello World", result.Name);
    }

    #endregion

    #region Indented / Non-Indented

    [Fact]
    public void ToSystemTextJsonString_Indented_ShouldContainNewlines()
    {
        var obj = new TestData { Id = 1, Name = "Test" };
        var json = obj.ToSystemTextJsonString(indented: true);
        Assert.Contains("\n", json);
    }

    [Fact]
    public void ToSystemTextJsonString_NotIndented_ShouldBeSingleLine()
    {
        var obj = new TestData { Id = 1, Name = "Test" };
        var json = obj.ToSystemTextJsonString(indented: false);
        Assert.DoesNotContain("\n", json);
    }

    #endregion

    #region IgnoreNull

    [Fact]
    public void ToSystemTextJsonString_IgnoreNull_ShouldOmitNullProperties()
    {
        var obj = new TestData { Id = 1, Name = null };
        var json = obj.ToSystemTextJsonString(indented: false, ignoreNull: true);
        Assert.DoesNotContain("\"Name\"", json);
    }

    [Fact]
    public void ToSystemTextJsonString_KeepNull_ShouldIncludeNullProperties()
    {
        var obj = new TestData { Id = 1, Name = null };
        var json = obj.ToSystemTextJsonString(indented: false, ignoreNull: false);
        Assert.Contains("\"Name\"", json);
    }

    #endregion

    #region FromSystemTextJsonString (Type overload)

    [Fact]
    public void FromSystemTextJsonString_WithType_ShouldDeserialize()
    {
        var json = """{"Id":99,"Name":"TypeTest"}""";
        var result = json.FromSystemTextJsonString(typeof(TestData)) as TestData;
        Assert.NotNull(result);
        Assert.Equal(99, result.Id);
        Assert.Equal("TypeTest", result.Name);
    }

    #endregion

    #region ToSystemTextJsonUtf8Bytes

    [Fact]
    public void ToSystemTextJsonUtf8Bytes_ShouldReturnNonEmptyBytes()
    {
        var obj = new TestData { Id = 1, Name = "Bytes" };
        using var bytes = obj.ToSystemTextJsonUtf8Bytes(indented: false, ignoreNull: false);
        Assert.NotNull(bytes);
        Assert.True(bytes.Length > 0);

        var json = bytes.ToString();
        Assert.Contains("\"Bytes\"", json);
    }

    /// <summary>
    /// 验证复用 JSON 写入器后，每个调用返回的字节块仍保持独立内容。
    /// </summary>
    [Fact]
    public void ToSystemTextJsonUtf8Bytes_ReusedWriter_ShouldKeepPayloadsIndependent()
    {
        using var first = new TestData { Id = 1, Name = "First" }.ToSystemTextJsonUtf8Bytes(indented: false, ignoreNull: false);
        using var second = new TestData { Id = 2, Name = "Second" }.ToSystemTextJsonUtf8Bytes(indented: false, ignoreNull: false);

        Assert.Contains("\"First\"", first.ToString());
        Assert.DoesNotContain("\"Second\"", first.ToString());
        Assert.Contains("\"Second\"", second.ToString());
    }

    /// <summary>写入器归还池后不能继续持有调用方的大缓冲区，两种缩进配置均需解除引用。</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WriteSystemTextJson_CompletedWrite_ShouldReleaseCallerBuffer(bool indented)
    {
        var service = new SystemTextJsonService();
        var bufferReference = WriteToTemporaryBuffer(service, indented);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        var retained = bufferReference.TryGetTarget(out _);
        GC.KeepAlive(service);
        Assert.False(retained);
    }

    /// <summary>将缓冲区生命周期限制在独立栈帧内，使弱引用只反映服务是否保留它。</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<ArrayBufferWriter<byte>> WriteToTemporaryBuffer(SystemTextJsonService service, bool indented)
    {
        var buffer = new ArrayBufferWriter<byte>(1024 * 1024);
        service.WriteSystemTextJson(buffer, new TestData { Id = 1, Name = "Buffer ownership" }, indented, false);
        return new WeakReference<ArrayBufferWriter<byte>>(buffer);
    }

    #endregion

    #region LocalTimeConverter

    /// <summary>复用写入器和缓冲区后，连续写入 256 个往返格式时间的临时分配应低于 1 KiB。</summary>
    [Fact]
    public void LocalTimeConverter_WritesBatchWithoutPerValueStrings()
    {
        var converter = new SystemTextJsonLocalTimeConverter();
        var time = new DateTime(2026, 11, 23, 6, 30, 0, DateTimeKind.Utc).AddTicks(1234567);
        var options = JsonSerializerOptions.Default;
        var buffer = new ArrayBufferWriter<byte>(16384);
        using var writer = new Utf8JsonWriter(buffer);
        writer.WriteStartArray();
        converter.Write(writer, time, options);
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 256; i++)
            converter.Write(writer, time, options);
        var bytes = GC.GetAllocatedBytesForCurrentThread() - start;
        writer.WriteEndArray();
        writer.Flush();
        using var values = JsonDocument.Parse(buffer.WrittenMemory);
        Assert.Equal(257, values.RootElement.GetArrayLength());
        Assert.Equal("2026-11-23T06:30:00.1234567Z", values.RootElement[256].GetString());
        Assert.True(bytes < 1024, $"批量写入分配 {bytes} 字节");
    }

    /// <summary>核对自定义格式、转义、时区转换、超长文本和可空值的 JSON 字节。</summary>
    [Fact]
    public void TimeConverters_PreserveFormatsAndEscaping()
    {
        var time = new DateTime(2026, 11, 23, 6, 30, 0, DateTimeKind.Utc).AddTicks(1234567);
        var offset = new DateTimeOffset(time).ToOffset(TimeSpan.FromHours(5.5));
        var day = DateOnly.FromDateTime(time);
        var clock = TimeOnly.FromDateTime(time);
        const string format = "yyyy/MM/dd '中文<>' HH:mm:ss.fffffff K";
        var longFormat = $"yyyy-MM-dd '{new string('日', 100)}'";
        var options = JsonSerializerOptions.Default;
        var buffer = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(buffer);
        writer.WriteStartArray();
        new SystemTextJsonLocalTimeConverter { DateTimeFormat = longFormat }.Write(writer, time, options);
        new SystemTextJsonDateTimeJsonConverter(format, true).Write(writer, time, options);
        new SystemTextJsonNullableDateTimeJsonConverter(format).Write(writer, time, options);
        new SystemTextJsonDateTimeOffsetJsonConverter("O").Write(writer, offset, options);
        new SystemTextJsonNullableDateTimeOffsetJsonConverter("O", true).Write(writer, offset, options);
        new SystemTextJsonDateOnlyJsonConverter("D").Write(writer, day, options);
        new SystemTextJsonNullableDateOnlyJsonConverter("d").Write(writer, day, options);
        new SystemTextJsonTimeOnlyJsonConverter("T").Write(writer, clock, options);
        new SystemTextJsonNullableTimeOnlyJsonConverter("t").Write(writer, clock, options);
        new SystemTextJsonNullableDateTimeJsonConverter().Write(writer, null, options);
        writer.WriteEndArray();
        writer.Flush();
        var expected = new[] { time.ToString(longFormat), time.ToLocalTime().ToString(format), time.ToString(format),
            offset.ToString("O"), offset.ToLocalTime().ToString("O"), day.ToString("D"), day.ToString("d"),
            clock.ToString("T"), clock.ToString("t"), null };
        Assert.Equal(JsonSerializer.SerializeToUtf8Bytes(expected), buffer.WrittenSpan.ToArray());
    }

    [Fact]
    public void LocalTimeConverter_ShouldSerializeDateTime()
    {
        var data = new DateTimeData { Time = new DateTime(2024, 6, 15, 12, 30, 45) };
        var json = data.ToSystemTextJsonString(indented: false);
        Assert.Contains("2024", json);
    }

    [Fact]
    public void LocalTimeConverter_ShouldDeserializeDateTime()
    {
        var json = """{"Time":"2024-06-15T12:30:45"}""";
        var result = json.FromSystemTextJsonString<DateTimeData>();
        Assert.NotNull(result);
        Assert.Equal(2024, result.Time.Year);
        Assert.Equal(6, result.Time.Month);
        Assert.Equal(15, result.Time.Day);
    }

    #endregion

    #region SystemTextJsonService GetOptions

    /// <summary>反射关闭时基础标量仍可编码，未声明合同不得由通用反射解析器补齐。</summary>
    [Fact]
    public void SetOptions_ReflectionPolicy_RestrictsUnknownContracts()
    {
        var options = new System.Text.Json.JsonSerializerOptions();
        SystemTextJsonService.SetOptions(options);
        options.MakeReadOnly();

        Assert.Equal("42", System.Text.Json.JsonSerializer.Serialize(42, options));
        Assert.Equal(42, System.Text.Json.JsonSerializer.Deserialize<int>("\"42\"", options));
        var version = new Version(1, 2, 3);
        if (System.Text.Json.JsonSerializer.IsReflectionEnabledByDefault)
        {
            Assert.Equal("\"1.2.3\"", System.Text.Json.JsonSerializer.Serialize(version, options));
            Assert.Equal(version, System.Text.Json.JsonSerializer.Deserialize<Version>("\"1.2.3\"", options));
        }
        else
        {
            Assert.Throws<NotSupportedException>(() => System.Text.Json.JsonSerializer.Serialize(version, options));
            Assert.Throws<NotSupportedException>(() => System.Text.Json.JsonSerializer.Deserialize<Version>("\"1.2.3\"", options));
        }
    }

    /// <summary>宿主显式提供的生成合同优先于基础默认值，字段命名与往返内容保持一致。</summary>
    [Fact]
    public void SetOptions_ExplicitGeneratedContract_RoundTrips()
    {
        var options = new System.Text.Json.JsonSerializerOptions { TypeInfoResolver = TestJsonSerializerContext.Default };
        SystemTextJsonService.SetOptions(options);
        Assert.Same(TestJsonSerializerContext.Default, options.TypeInfoResolverChain[0]);

        var json = System.Text.Json.JsonSerializer.Serialize(new TestData { Id = 73, Name = "静态合同" }, options);
        Assert.Equal("{\"id\":73,\"name\":\"静态合同\"}", json);
        var restored = System.Text.Json.JsonSerializer.Deserialize<TestData>(json, options);
        Assert.NotNull(restored);
        Assert.Equal(73, restored.Id);
        Assert.Equal("静态合同", restored.Name);
    }

    /// <summary>所有 UTF-8 读取入口均使用已注册的生成合同和字符串数字规则，并保留显式选项的严格校验。</summary>
    [Theory]
    [InlineData("sequence-generic", false)]
    [InlineData("sequence-type", false)]
    [InlineData("span-generic", false)]
    [InlineData("reader-generic", false)]
    [InlineData("reader-type", false)]
    [InlineData("sequence-generic", true)]
    [InlineData("sequence-type", true)]
    [InlineData("span-generic", true)]
    [InlineData("reader-generic", true)]
    [InlineData("reader-type", true)]
    public void FromSystemTextJsonString_Utf8Inputs_RespectConfiguredOptions(string entryPoint, bool explicitOptions)
    {
        var payload = """{"id":"73","name":"静态合同"}"""u8.ToArray();
        var options = explicitOptions
            ? new System.Text.Json.JsonSerializerOptions
            {
                TypeInfoResolver = TestJsonSerializerContext.Default,
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
            }
            : null;

        if (explicitOptions)
        {
            Assert.Throws<System.Text.Json.JsonException>(() => ReadUtf8TestData(entryPoint, payload, options));
            return;
        }

        var restored = ReadUtf8TestData(entryPoint, payload, options);
        Assert.NotNull(restored);
        Assert.Equal(73, restored.Id);
        Assert.Equal("静态合同", restored.Name);
    }

    /// <summary>通过真实公开重载读取同一份 UTF-8 输入，保持 reader 位于测试栈帧内。</summary>
    private static TestData? ReadUtf8TestData(string entryPoint, byte[] payload, System.Text.Json.JsonSerializerOptions? options)
    {
        var sequence = new ReadOnlySequence<byte>(payload);
        var reader = new System.Text.Json.Utf8JsonReader(payload);
        return entryPoint switch
        {
            "sequence-generic" => sequence.FromSystemTextJsonString<TestData>(options),
            "sequence-type" => (TestData?)sequence.FromSystemTextJsonString(typeof(TestData), options),
            "span-generic" => ((ReadOnlySpan<byte>)payload).FromSystemTextJsonString<TestData>(options),
            "reader-generic" => reader.FromSystemTextJsonString<TestData>(options),
            "reader-type" => (TestData?)reader.FromSystemTextJsonString(typeof(TestData), options),
            _ => throw new ArgumentOutOfRangeException(nameof(entryPoint))
        };
    }

    [Fact]
    public void GetOptions_SameParams_ShouldReturnIsolatedInstances()
    {
        var opt1 = SystemTextJsonService.GetOptions(true, true);
        var opt2 = SystemTextJsonService.GetOptions(true, true);
        Assert.NotSame(opt1, opt2);
    }

    [Fact]
    public void GetOptions_DifferentParams_ShouldReturnDifferentInstances()
    {
        var opt1 = SystemTextJsonService.GetOptions(true, true);
        var opt2 = SystemTextJsonService.GetOptions(false, true);
        Assert.NotSame(opt1, opt2);
    }

    #endregion





}
public class TestData
{
    public int Id { get; set; }
    public string? Name { get; set; }
}

public class LongData
{
    public long Value { get; set; }
}

public class ULongData
{
    public ulong Value { get; set; }
}

public class DateTimeData
{
    public DateTime Time { get; set; }
}

[JsonSerializable(typeof(TestData[]))]
[JsonSerializable(typeof(LongData[]))]
[JsonSerializable(typeof(ULongData[]))]
[JsonSerializable(typeof(DateTimeData[]))]
public partial class TestJsonSerializerContext : JsonSerializerContext
{
}
