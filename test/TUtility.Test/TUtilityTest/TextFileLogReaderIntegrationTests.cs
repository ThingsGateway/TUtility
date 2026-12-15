using Microsoft.Extensions.Logging;

using System.Text.Json;

using Xunit;

namespace TUtility.Test.CommonTest;

public class TextFileLogReaderIntegrationTests : IDisposable
{
    private readonly string _testLogDir;

    public TextFileLogReaderIntegrationTests()
    {
        _testLogDir = Path.Combine(Path.GetTempPath(), $"TextFileLogReaderIntegrationTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testLogDir);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_testLogDir))
            {
                Directory.Delete(_testLogDir, true);
            }
        }
        catch
        {
        }
    }

    #region 基础写入读取测试

    [Fact]
    public async Task WriteAndRead_SimpleMessage_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        log.Log(LogLevel.Information, null, "Test message", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Equal("Test message", logResult.Content![0].Message);
        Assert.Equal(LogLevel.Information, logResult.Content![0].LogLevel);
    }

    [Fact]
    public async Task WriteAndRead_MultipleMessages_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        log.Log(LogLevel.Debug, null, "Debug message", null);
        log.Log(LogLevel.Information, null, "Info message", null);
        log.Log(LogLevel.Warning, null, "Warning message", null);
        log.Log(LogLevel.Error, null, "Error message", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Equal(4, logResult.Content!.Length);
    }

    #endregion

    #region 日志级别过滤测试

    [Fact]
    public async Task WriteAndRead_FilterByLogLevel_ShouldReturnOnlyMatching()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        log.Log(LogLevel.Debug, null, "Debug message", null);
        log.Log(LogLevel.Information, null, "Info message", null);
        log.Log(LogLevel.Warning, null, "Warning message", null);
        log.Log(LogLevel.Error, null, "Error message", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Warning);
        Assert.True(logResult.IsSuccess);
        Assert.Equal(2, logResult.Content!.Length);
        Assert.All(logResult.Content, item => Assert.True(item.LogLevel >= LogLevel.Warning));
    }

    #endregion

    #region 异常写入读取测试

    [Fact]
    public async Task WriteAndRead_WithException_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        var exception = new InvalidOperationException("Test exception");
        log.Log(LogLevel.Error, null, "Error occurred", exception);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Equal("Error occurred", logResult.Content![0].Message);
        Assert.Equal(LogLevel.Error, logResult.Content![0].LogLevel);
        Assert.NotNull(logResult.Content![0].ExceptionString);
        Assert.Contains("InvalidOperationException", logResult.Content![0].ExceptionString);
        Assert.Contains("Test exception", logResult.Content![0].ExceptionString);
    }

    [Fact]
    public async Task WriteAndRead_WithNestedException_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        var innerException = new ArgumentException("Inner error");
        var exception = new InvalidOperationException("Outer error", innerException);
        log.Log(LogLevel.Error, null, "Nested error", exception);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.NotNull(logResult.Content![0].ExceptionString);
        Assert.Contains("InvalidOperationException", logResult.Content![0].ExceptionString);
    }

    #endregion

    #region 特殊字符测试

    [Fact]
    public async Task WriteAndRead_TabCharacter_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        log.Log(LogLevel.Information, null, "Message with\ttab", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Equal("Message with\ttab", logResult.Content![0].Message);
    }

    [Fact]
    public async Task WriteAndRead_NewlineCharacter_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        log.Log(LogLevel.Information, null, "Message with\nnewline", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Equal("Message with\nnewline", logResult.Content![0].Message);
    }

    [Fact]
    public async Task WriteAndRead_CarriageReturn_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        log.Log(LogLevel.Information, null, "Message with\rcarriage return", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Equal("Message with\rcarriage return", logResult.Content![0].Message);
    }

    [Fact]
    public async Task WriteAndRead_Backslash_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        log.Log(LogLevel.Information, null, "Message with\\backslash", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Equal("Message with\\backslash", logResult.Content![0].Message);
    }

    [Fact]
    public async Task WriteAndRead_MixedSpecialCharacters_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        log.Log(LogLevel.Information, null, "Mixed:\t\\tab\nnewline\rcr\\backslash", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Equal("Mixed:\t\\tab\nnewline\rcr\\backslash", logResult.Content![0].Message);
    }

    #endregion

    #region JSON内容测试

    [Fact]
    public async Task WriteAndRead_JsonContent_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        var jsonData = new { Name = "Test", Value = 123, Items = new[] { 1, 2, 3 } };
        var json = JsonSerializer.Serialize(jsonData);
        log.Log(LogLevel.Information, null, $"JSON: {json}", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Contains("JSON:", logResult.Content![0].Message);
        Assert.Contains("Test", logResult.Content![0].Message);
        Assert.Contains("123", logResult.Content![0].Message);
    }

    [Fact]
    public async Task WriteAndRead_ComplexJsonObject_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        var complexObject = new
        {
            Id = Guid.NewGuid(),
            Timestamp = DateTime.UtcNow,
            Data = new Dictionary<string, object>
            {
                { "key1", "value1" },
                { "key2", 42 },
                { "key3", true }
            }
        };
        var json = JsonSerializer.Serialize(complexObject);
        log.Log(LogLevel.Information, null, $"Complex: {json}", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Contains("Complex:", logResult.Content![0].Message);
    }

    #endregion

    #region 多种类型测试

    [Fact]
    public async Task WriteAndRead_NumericTypes_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        log.Log(LogLevel.Information, null, $"Int: {int.MaxValue}, Double: {3.14159}, Decimal: {decimal.MaxValue}", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Contains("Int:", logResult.Content![0].Message);
        Assert.Contains("Double:", logResult.Content![0].Message);
        Assert.Contains("Decimal:", logResult.Content![0].Message);
    }

    [Fact]
    public async Task WriteAndRead_DateTime_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        var now = DateTime.UtcNow;
        var utcNow = DateTime.UtcNow;
        log.Log(LogLevel.Information, null, $"Local: {now:O}, UTC: {utcNow:O}", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Contains("Local:", logResult.Content![0].Message);
        Assert.Contains("UTC:", logResult.Content![0].Message);
    }

    [Fact]
    public async Task WriteAndRead_Guid_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        var guid = Guid.NewGuid();
        log.Log(LogLevel.Information, null, $"GUID: {guid}", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Contains(guid.ToString(), logResult.Content![0].Message);
    }

    #endregion

    #region Unicode和Emoji测试

    [Fact]
    public async Task WriteAndRead_UnicodeCharacters_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        log.Log(LogLevel.Information, null, "中文测试 日本語 한국어 العربية עברית", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Contains("中文测试", logResult.Content![0].Message);
        Assert.Contains("日本語", logResult.Content![0].Message);
        Assert.Contains("한국어", logResult.Content![0].Message);
    }

    [Fact]
    public async Task WriteAndRead_EmojiCharacters_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        log.Log(LogLevel.Information, null, "Emoji: 😀 🎉 🚀 ✅ ❌", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Contains("😀", logResult.Content![0].Message);
        Assert.Contains("🎉", logResult.Content![0].Message);
        Assert.Contains("🚀", logResult.Content![0].Message);
    }

    #endregion

    #region 边界情况测试

    [Fact]
    public async Task WriteAndRead_EmptyMessage_ShouldWork()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        log.Log(LogLevel.Information, null, "", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Equal("", logResult.Content![0].Message);
    }

    [Fact]
    public async Task WriteAndRead_VeryLongMessage_ShouldMatch()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        var longMessage = new string('A', 10000);
        log.Log(LogLevel.Information, null, longMessage, null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);
        Assert.Equal(longMessage, logResult.Content![0].Message);
    }

    #endregion

    #region 倒序读取测试

    [Fact]
    public async Task WriteAndRead_ShouldReturnInReverseOrder()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        for (int i = 0; i < 5; i++)
        {
            log.Log(LogLevel.Information, null, $"Message {i}", null);
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Equal(5, logResult.Content!.Length);
        Assert.StartsWith("Message 4", logResult.Content![0].Message);
        Assert.StartsWith("Message 0", logResult.Content![4].Message);
    }

    #endregion

    #region 行数限制测试

    [Fact]
    public async Task WriteAndRead_WithLineCount_ShouldReturnLimitedLines()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        for (int i = 0; i < 100; i++)
        {
            log.Log(LogLevel.Information, null, $"Message {i}", null);
        }

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace, 10);
        Assert.True(logResult.IsSuccess);
        Assert.Equal(10, logResult.Content!.Length);
    }

    #endregion

    #region 并发写入读取测试

    [Fact]
    public async Task WriteAndRead_ConcurrentWrites_ShouldReadAllMessages()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        const int taskCount = 5;
        const int messagesPerTask = 20;

        var tasks = Enumerable.Range(0, taskCount).Select(taskId =>
        {
            return Task.Run(() =>
            {
                for (int i = 0; i < messagesPerTask; i++)
                {
                    log.Log(LogLevel.Information, null, $"Task{taskId}_Message{i}", null);
                }
            });
        });

        await Task.WhenAll(tasks);
        await Task.Delay(4000, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace, taskCount * messagesPerTask + 10);
        Assert.True(logResult.IsSuccess);
        Assert.Equal(taskCount * messagesPerTask, logResult.Content!.Length);
    }

    #endregion

    #region 缓存验证测试

    [Fact]
    public async Task WriteAndRead_CacheValidation_ShouldRefreshOnFileChange()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        log.Log(LogLevel.Information, null, "First message", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult1 = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult1.IsSuccess);
        Assert.Single(logResult1.Content!);

        log.Log(LogLevel.Information, null, "Second message", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var logResult2 = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult2.IsSuccess);
        Assert.Equal(2, logResult2.Content!.Length);
    }

    #endregion

    #region TSV格式验证测试

    [Fact]
    public async Task WriteAndRead_TsvFormat_ShouldParseCorrectly()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        log.Log(LogLevel.Information, null, "Test message", null);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);

        var logData = logResult.Content![0];
        Assert.NotNull(logData.LogTime);
        Assert.Equal(LogLevel.Information, logData.LogLevel);
        Assert.Equal("Test message", logData.Message);
        Assert.Null(logData.ExceptionString);
    }

    [Fact]
    public async Task WriteAndRead_TsvFormatWithException_ShouldParseCorrectly()
    {
        var log = TextFileLog.Create(_testLogDir);
        log.LogLevel = LogLevel.Trace;

        var ex = new Exception("Test exception");
        log.Log(LogLevel.Error, null, "Error message", ex);

        await Task.Delay(1500, TestContext.Current.CancellationToken);

        var filesResult = TextFileReader.GetLogFiles(_testLogDir);
        Assert.True(filesResult.IsSuccess);

        var logResult = TextFileReader.LastLogData(filesResult.Content![0], LogLevel.Trace);
        Assert.True(logResult.IsSuccess);
        Assert.Single(logResult.Content!);

        var logData = logResult.Content![0];
        Assert.NotNull(logData.LogTime);
        Assert.Equal(LogLevel.Error, logData.LogLevel);
        Assert.Equal("Error message", logData.Message);
        Assert.NotNull(logData.ExceptionString);
    }

    #endregion
}
