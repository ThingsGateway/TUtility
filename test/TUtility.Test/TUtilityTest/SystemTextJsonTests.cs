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

    #endregion

    #region SafeInt64Converter

    [Fact]
    public void SafeInt64Converter_LargeValue_ShouldSerializeAsString()
    {
        var data = new LongData { Value = long.MaxValue };
        var json = data.ToSystemTextJsonString(indented: false);
        Assert.Contains($"\"{long.MaxValue}\"", json);
    }

    [Fact]
    public void SafeInt64Converter_SmallValue_ShouldSerializeAsNumber()
    {
        var data = new LongData { Value = 42 };
        var json = data.ToSystemTextJsonString(indented: false);
        Assert.Contains("42", json);
    }

    [Fact]
    public void SafeInt64Converter_ShouldDeserializeFromString()
    {
        var json = $$$"""{"Value":"{{{long.MaxValue}}}"}""";
        var result = json.FromSystemTextJsonString<LongData>();
        Assert.NotNull(result);
        Assert.Equal(long.MaxValue, result.Value);
    }

    [Fact]
    public void SafeInt64Converter_ShouldDeserializeFromNumber()
    {
        var json = """{"Value":42}""";
        var result = json.FromSystemTextJsonString<LongData>();
        Assert.NotNull(result);
        Assert.Equal(42, result.Value);
    }

    #endregion

    #region SafeUInt64Converter

    [Fact]
    public void SafeUInt64Converter_LargeValue_ShouldSerializeAsString()
    {
        var data = new ULongData { Value = ulong.MaxValue };
        var json = data.ToSystemTextJsonString(indented: false);
        Assert.Contains($"\"{ulong.MaxValue}\"", json);
    }

    [Fact]
    public void SafeUInt64Converter_SmallValue_ShouldSerializeAsNumber()
    {
        var data = new ULongData { Value = 100 };
        var json = data.ToSystemTextJsonString(indented: false);
        Assert.Contains("100", json);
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
    public void GetOptions_SameParams_ShouldReturnSameInstance()
    {
        var opt1 = SystemTextJsonService.GetOptions(true, true);
        var opt2 = SystemTextJsonService.GetOptions(true, true);
        Assert.Same(opt1, opt2);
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