using System.Buffers;
using System.Runtime.CompilerServices;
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
