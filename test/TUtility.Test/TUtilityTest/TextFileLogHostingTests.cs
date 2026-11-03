using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using TouchSocket.Core;

using Xunit;

using LogLevel = TouchSocket.Core.LogLevel;

namespace TUtility.Test.CommonTest;

/// <summary>验证宿主业务日志的文件与系统输出、配置边界和停止落盘。</summary>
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

    /// <summary>业务日志写入查询所用的共享文件，释放容器必须落盘并关闭文件。</summary>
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
                var log = provider.GetRequiredService<ILog>();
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

    /// <summary>宿主异步释放业务依赖后再关闭日志，收尾记录同时进入文件和 Microsoft 管道。</summary>
    [Fact]
    public async Task AsyncHostDisposal_PreservesDependencyShutdownLogs()
    {
        var directory = Path.Combine(Path.GetTempPath(), "host-log-shutdown-" + Guid.NewGuid().ToString("N"));
        try
        {
            var captured = new RecordingMicrosoftLogProvider();
            var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { DisableDefaults = true });
            builder.Configuration["LoggerOptions:LogPath"] = directory;
            builder.Services.AddLogging(logging => logging.AddProvider(captured));
            builder.Services.AddTextFileLog(builder.Configuration);
            builder.Services.AddSingleton<AsyncShutdownLogService>();
            var host = builder.Build();
            AsyncShutdownLogService service;
            await using (var hostDisposal = (IAsyncDisposable)host)
            {
                service = host.Services.GetRequiredService<AsyncShutdownLogService>();
                await host.StartAsync(TestContext.Current.CancellationToken);
                await host.StopAsync(TestContext.Current.CancellationToken);
            }

            Assert.True(service.Disposed);
            var systemEntry = Assert.Single(captured.Entries, entry => entry.Category == nameof(AsyncShutdownLogService));
            Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Information, systemEntry.Level);
            var file = Assert.Single(Directory.GetFiles(directory, "*.log"));
            using (File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            var fileEntry = Assert.Single(TextFileReader.LastLogData(file, LogLevel.Trace).Content!);
            Assert.Equal(systemEntry.Message, fileEntry.Message);
            Assert.Equal(nameof(AsyncShutdownLogService), fileEntry.Source);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    /// <summary>业务记录同时抵达文件与 Microsoft 提供器，保留来源、等级和异常，且各输出只出现一次。</summary>
    [Fact]
    public async Task BusinessLogs_ReachFileAndMicrosoftProvider()
    {
        var directory = Path.Combine(Path.GetTempPath(), "host-log-forward-" + Guid.NewGuid().ToString("N"));
        try
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LoggerOptions:LogPath"] = directory
            }).Build();
            var captured = new RecordingMicrosoftLogProvider();
            var services = new ServiceCollection().AddLogging(logging => logging.AddProvider(captured));
            services.AddTextFileLog(configuration);
            var exception = new InvalidOperationException("business-log-detail");
            await using (var provider = services.BuildServiceProvider())
            {
                var log = provider.GetRequiredService<ILog>();
                log.Info("business", "business-info");
                log.Log(LogLevel.Error, "business", "business-error", exception);
            }

            Assert.Collection(captured.Entries,
                entry =>
                {
                    Assert.Equal("business", entry.Category);
                    Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Information, entry.Level);
                    Assert.Equal("business-info", entry.Message);
                },
                entry =>
                {
                    Assert.Equal("business", entry.Category);
                    Assert.Equal(Microsoft.Extensions.Logging.LogLevel.Error, entry.Level);
                    Assert.Equal("business-error", entry.Message);
                    Assert.Same(exception, entry.Exception);
                });
            var entries = TextFileReader.LastLogData(Assert.Single(Directory.GetFiles(directory, "*.log")), LogLevel.Trace);
            Assert.True(entries.IsSuccess, entries.ErrorMessage);
            Assert.Collection(entries.Content!.Reverse(),
                entry => Assert.Equal("business-info", entry.Message),
                entry =>
                {
                    Assert.Equal("business", entry.Source);
                    Assert.Equal("business-error", entry.Message);
                    Assert.Equal(LogLevel.Error, entry.LogLevel);
                    Assert.Contains("business-log-detail", entry.ExceptionString, StringComparison.Ordinal);
                });
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    /// <summary>文件阈值不能截断系统警告，Microsoft 提供器的阈值也不能截断文件记录。</summary>
    [Theory]
    [InlineData("Error", Microsoft.Extensions.Logging.LogLevel.Warning, 2, 1)]
    [InlineData("Info", Microsoft.Extensions.Logging.LogLevel.Critical, 0, 2)]
    public async Task BusinessLogs_RespectIndependentOutputLevels(string fileLevel, Microsoft.Extensions.Logging.LogLevel microsoftLevel, int microsoftCount, int fileCount)
    {
        var directory = Path.Combine(Path.GetTempPath(), "host-log-levels-" + Guid.NewGuid().ToString("N"));
        try
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LoggerOptions:LogPath"] = directory,
                ["LoggerOptions:LogLevel"] = fileLevel
            }).Build();
            var captured = new RecordingMicrosoftLogProvider();
            var services = new ServiceCollection().AddLogging(logging => logging.AddProvider(captured).SetMinimumLevel(microsoftLevel));
            services.AddTextFileLog(configuration);
            await using (var provider = services.BuildServiceProvider())
            {
                var log = provider.GetRequiredService<ILog>();
                log.Warning("business", "business-warning");
                log.Error("business", "business-error");
            }

            Assert.Equal(microsoftCount, captured.Entries.Length);
            var entries = TextFileReader.LastLogData(Assert.Single(Directory.GetFiles(directory, "*.log")), LogLevel.Trace);
            Assert.True(entries.IsSuccess, entries.ErrorMessage);
            Assert.Equal(fileCount, entries.Content!.Length);
            Assert.Equal("business-error", entries.Content[0].Message);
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
