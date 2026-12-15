using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using Xunit;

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

    /// <summary>宿主按配置的信息级别写入共享日志，释放容器时落盘并关闭文件。</summary>
    [Theory]
    [InlineData("Info")]
    [InlineData(nameof(LogLevel.Information))]
    public async Task DisposeHostServices_FlushesAndReleasesSharedTextFile(string level)
    {
        var directory = Path.Combine(Path.GetTempPath(), "text-log-host-" + Guid.NewGuid().ToString("N"));
        try
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["LoggerOptions:LogPath"] = directory,
                ["LoggerOptions:LogFileMaxMegabytes"] = "1",
                ["LoggerOptions:LogFileBackups"] = "3",
                [$"{nameof(LoggerOptions)}:{nameof(LoggerOptions.LogLevel)}"] = level,
                [$"{nameof(LoggerOptions)}:{nameof(LoggerOptions.ConsoleLogLevel)}"] = level
            }).Build();
            var services = new ServiceCollection().AddTextFileLog(configuration);
            await using (var provider = services.BuildServiceProvider())
            {
                var log = provider.GetRequiredService<ILogger>();
                log.LogSource(LogLevel.Information, "host-test", "last-message-before-stop");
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
                var log = provider.GetRequiredService<ILogger>();
                log.LogSource(LogLevel.Information, "business", "business-info");
                log.LogSource(LogLevel.Error, "business", "business-error", exception);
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

    /// <summary>默认关闭调试时仅对指定宿主类别求值，绑定类别和动态来源均保留原文、异常与独立事件名。</summary>
    [Fact]
    public async Task BusinessLogs_FilterBeforeInterpolationAndKeepCategoryOverrides()
    {
        var directory = Path.Combine(Path.GetTempPath(), "host-log-category-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var configuration = new ConfigurationManager();
            configuration["LoggerOptions:LogPath"] = directory;
            configuration["LoggerOptions:LogLevel"] = "Information";
            var captured = new RecordingMicrosoftLogProvider();
            var services = new ServiceCollection().AddTextFileLog(configuration);
            services.AddLogging(logging => logging.AddProvider(captured).SetMinimumLevel(LogLevel.Warning)
                .AddFilter("CompletionController", LogLevel.Debug));
            var error = new InvalidOperationException("detail");
            await using (var provider = services.BuildServiceProvider())
            {
                var log = provider.GetRequiredService<ILogger>();
                var enabled = log.ForCategory("CompletionController");
                var disabled = log.ForCategory("OtherController");
                Assert.False(log.IsEnabled(LogLevel.Debug));
                Assert.False(disabled.IsEnabled(LogLevel.Debug));
                Assert.True(enabled.IsEnabled(LogLevel.Debug));
                Assert.False(enabled.IsEnabled(LogLevel.None));
                var evaluated = 0;
                disabled.LogSource(LogLevel.Debug, "OtherController", $"skip {++evaluated}");
                log.LogSource(LogLevel.Debug, "OtherController", $"skip {++evaluated}");
                Assert.Equal(0, evaluated);
                log.LogSource(LogLevel.Debug, "CompletionController", $"{{raw}} {++evaluated:D2}", error);
                enabled.Log(LogLevel.Debug, new EventId(10, "Request"), "event", null, static (text, _) => text);
                disabled.LogSource(LogLevel.Information, "OtherController", $"file {++evaluated}");
                Assert.Equal(2, evaluated);
            }
            Assert.Collection(captured.Entries,
                entry =>
                {
                    Assert.Equal("CompletionController", entry.Category);
                    Assert.Equal("{raw} 01", entry.Message);
                    Assert.Same(error, entry.Exception);
                },
                static entry =>
                {
                    Assert.Equal("CompletionController", entry.Category);
                    Assert.Equal("event", entry.Message);
                });
            var file = Assert.Single(Directory.GetFiles(directory, "*.log"));
            var entry = Assert.Single(TextFileReader.LastLogData(file, LogLevel.Trace).Content!);
            Assert.Equal("file 2", entry.Message);
            Assert.Equal("OtherController", entry.Source);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    /// <summary>服务转发子进程日志时按显式来源分流，服务自身的结构化事件名不会改变绑定分类。</summary>
    [Theory]
    [InlineData("GatewaySupervisor", "GatewayApp")]
    [InlineData("StudioProjectService", "DevRuntime")]
    public async Task BoundService_ForwardedOutputUsesItsOwnHostFilter(string service, string process)
    {
        var directory = Path.Combine(Path.GetTempPath(), "host-log-forward-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var configuration = new ConfigurationManager();
            configuration["LoggerOptions:LogPath"] = directory;
            configuration["LoggerOptions:LogLevel"] = "Error";
            var captured = new RecordingMicrosoftLogProvider();
            var services = new ServiceCollection().AddTextFileLog(configuration);
            services.AddLogging(logging => logging.AddProvider(captured).SetMinimumLevel(LogLevel.Error)
                .AddFilter(process, LogLevel.Debug));
            await using var provider = services.BuildServiceProvider();
            var logger = provider.GetRequiredService<ILogger>();
            var parent = logger.ForCategory(service);
            var child = logger.ForCategory(process);
            var evaluated = 0;
            parent.LogSource(LogLevel.Warning, process, "output {raw}");
            parent.LogSource(LogLevel.Debug, process, $"forwarded {++evaluated}");
            child.LogSource(LogLevel.Debug, service, $"hidden {++evaluated}");
            child.LogSource(LogLevel.Warning, service, "hidden");
            child.Log(LogLevel.Debug, new EventId(1, service), "event", null, static (text, _) => text);
            Assert.Equal(1, evaluated);
            Assert.Equal(["output {raw}", "forwarded 1", "event"], captured.Entries.Select(entry => entry.Message));
            Assert.All(captured.Entries, entry => Assert.Equal(process, entry.Category));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    /// <summary>文件阈值不能截断系统警告，Microsoft 提供器的阈值也不能截断文件记录。</summary>
    [Theory]
    [InlineData("Error", Microsoft.Extensions.Logging.LogLevel.Warning, 2, 1)]
    [InlineData("Information", Microsoft.Extensions.Logging.LogLevel.Critical, 0, 2)]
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
                var log = provider.GetRequiredService<ILogger>();
                log.LogSource(LogLevel.Warning, "business", "business-warning");
                log.LogSource(LogLevel.Error, "business", "business-error");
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
                log.Log(LogLevel.Information, "rotation", $"{index}:{payload}", null!);
            log.LogSource(LogLevel.Information, "rotation", "rotation-finished");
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
                provider.GetRequiredService<ILogger>().LogSource(LogLevel.Information, "entry\t中文\nsource", string.Concat(Enumerable.Repeat("中文🙂", 50_000)));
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
