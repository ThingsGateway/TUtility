using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using TouchSocket.Core;

using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>验证宿主直接使用文本日志时的配置边界、共享实例与停止落盘。</summary>
public sealed class TextFileLogHostingTests
{
    /// <summary>文件大小和保留数量必须为正数，避免产生无界宿主日志。</summary>
    [Theory]
    [InlineData("LogFileMaxMegabytes", 0)]
    [InlineData("LogFileMaxMegabytes", -1)]
    [InlineData("LogFileBackups", 0)]
    [InlineData("LogFileBackups", -1)]
    public void AddTextFileLog_RejectsUnboundedConfiguration(string name, int value)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"LoggerOptions:{name}"] = value.ToString(System.Globalization.CultureInfo.InvariantCulture)
        }).Build();
        Assert.Throws<ArgumentException>(() => new ServiceCollection().AddTextFileLog(configuration));
    }

    /// <summary>业务接口与文件查询共享一个实例，释放容器必须落盘并关闭文件。</summary>
    [Fact]
    public async Task DisposeHostServices_FlushesAndReleasesSharedTextFile()
    {
        var directory = Path.Combine(Path.GetTempPath(), "text-log-host-" + Guid.NewGuid().ToString("N"));
        try
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LoggerOptions:LogPath"] = directory,
                ["LoggerOptions:LogFileMaxMegabytes"] = "1",
                ["LoggerOptions:LogFileBackups"] = "3"
            }).Build();
            var services = new ServiceCollection().AddTextFileLog(configuration);
            await using (var provider = services.BuildServiceProvider())
            {
                var fileLog = provider.GetRequiredService<TextFileLog>();
                var log = provider.GetRequiredService<ILog>();
                Assert.Same(fileLog, log);
                log.Info("host-test", "last-message-before-stop");
            }

            var file = Assert.Single(Directory.GetFiles(directory, "*.log"));
            using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            var entries = TextFileReader.LastLogData(file, LogLevel.Trace);
            Assert.True(entries.IsSuccess, entries.ErrorMessage);
            var entry = Assert.Single(entries.Content!);
            Assert.Equal("last-message-before-stop", entry.Message);
            Assert.Equal("host-test", entry.Source);
            Assert.True(DateTime.TryParseExact(entry.LogTime, "O", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind, out var timestamp));
            Assert.Equal(DateTimeKind.Utc, timestamp.Kind);

            await using var restarted = services.BuildServiceProvider();
            Assert.Equal(directory, restarted.GetRequiredService<TextFileLog>().LogPath);
            Assert.Equal("last-message-before-stop", Assert.Single(TextFileReader.LastLogData(file, LogLevel.Trace).Content!).Message);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    /// <summary>同一批写入必须触发文件轮转，定时清理后只保留配置数量的最新文件。</summary>
    [Theory]
    [InlineData("{0:yyyy_MM_dd}.log")]
    [InlineData("{0:yyyy_MM_dd}.txt")]
    public async Task BatchedWrites_RotateAtFileLimitAndCleanOldFiles(string fileFormat)
    {
        var directory = Path.Combine(Path.GetTempPath(), "text-log-limits-" + Guid.NewGuid().ToString("N"));
        var log = TextFileLog.Create(directory, fileFormat);
        var extension = Path.GetExtension(fileFormat);
        log.MaxMegabytes = 1;
        log.Backups = 3;
        log.DateTimeFormat = "O";
        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        try
        {
            var payload = new string('x', 60_000);
            for (var index = 0; index < 100; index++)
                log.Log(LogLevel.Info, "rotation", $"{index}:{payload}", null!);
            log.Info("rotation", "rotation-finished");
            while (!Directory.Exists(directory)
                || !Directory.EnumerateFiles(directory, $"*{extension}").Any(file =>
                    TextFileReader.LastLogData(file, LogLevel.Trace, 100).Content?.Any(entry => entry.Message == "rotation-finished") == true)
                || Directory.GetFiles(directory, $"*{extension}").Length > 3)
                await Task.Delay(25, budget.Token);

            await log.DisposeAsync();
            var files = Directory.GetFiles(directory, $"*{extension}");
            Assert.InRange(files.Length, 2, 3);
            Assert.All(files, file => Assert.InRange(new FileInfo(file).Length, 1, 1024 * 1024));
            Assert.Contains(files, file => TextFileReader.LastLogData(file, LogLevel.Trace, 100).Content?.Any(entry => entry.Message == "rotation-finished") == true);
        }
        finally
        {
            await log.DisposeAsync();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    /// <summary>过长多字节消息在宿主配置的上限内截断，日志页面仍能读取并保留完整字符。</summary>
    [Fact]
    public async Task OversizedEntry_RemainsReadableWithinConfiguredLimit()
    {
        var directory = Path.Combine(Path.GetTempPath(), "text-log-entry-" + Guid.NewGuid().ToString("N"));
        try
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LoggerOptions:LogPath"] = directory
            }).Build();
            await using (var provider = new ServiceCollection().AddTextFileLog(configuration).BuildServiceProvider())
            {
                provider.GetRequiredService<ILog>().Info("entry\t中文\nsource", string.Concat(Enumerable.Repeat("中文🙂", 50_000)));
            }
            var file = Assert.Single(Directory.GetFiles(directory, "*.log"));
            Assert.InRange(new FileInfo(file).Length, 1, 96 * 1024 + 2);
            var entry = Assert.Single(TextFileReader.LastLogData(file, LogLevel.Trace).Content!);
            Assert.Equal("entry\t中文\nsource", entry.Source);
            Assert.EndsWith("...[truncated]", entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("\uFFFD", entry.Message, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }
}
