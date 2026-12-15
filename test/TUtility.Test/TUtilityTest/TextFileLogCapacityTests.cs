using Microsoft.Extensions.Logging;

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

using TouchSocket.Core;

using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>日志默认设置属于进程，容量用例独占执行并恢复原设置。</summary>
[CollectionDefinition(nameof(TextFileLogCapacityCollection), DisableParallelization = true)]
public sealed class TextFileLogCapacityCollection;

/// <summary>用真实文件写入失败暂存待办，再验证配置容量与恢复后的完整日志。</summary>
[Collection(nameof(TextFileLogCapacityCollection))]
public sealed class TextFileLogCapacityTests(ITestOutputHelper output)
{
    /// <summary>格式化期间结束日志实例后，旧生产者不能再向已停止队列发布；清理不响应测试取消，确保释放生产者并排空停止前的记录。</summary>
    [Fact]
    public async Task DisposeWhileFormatting_DoesNotLeavePendingAfterStop()
    {
        var root = Path.Combine(Path.GetTempPath(), nameof(TextFileLogCapacityTests), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        await using var log = TextFileLog.Create(root, "lifetime.log");
        log.MaxMegabytes = 0;
        log.LogLevel = LogLevel.Information;
        log.Log(LogLevel.Information, null!, "before-stop", null!);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var source = new BlockingLogSource(entered, release, TestContext.Current.CancellationToken);
        var writing = Task.Run(() => log.Log(LogLevel.Information, source, "during-formatting", null!), TestContext.Current.CancellationToken);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            await log.SafeDisposeAsync().WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken);
            release.Set();
            await writing.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            log.Log(LogLevel.Information, null!, "after-stop", null!);
            Assert.Equal(0, log.PendingCount);
            Assert.Equal(0, log.DroppedCount);
            var lines = File.ReadAllLines(Path.Combine(root, "lifetime.log"));
            Assert.Single(lines);
            Assert.EndsWith("before-stop", lines[0]);
        }
        finally
        {
            release.Set();
            await writing.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
            await log.SafeDisposeAsync();
            Directory.Delete(root, true);
        }
    }

    /// <summary>调低运行预算不淘汰已经接纳的记录，积压低于新预算后恢复接收且拒收计数守恒。</summary>
    [Fact]
    public async Task LowerCapacity_PreservesPendingAndResumesAfterDrain()
    {
        var root = Path.Combine(Path.GetTempPath(), nameof(TextFileLogCapacityTests), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        await using var log = TextFileLog.Create(root, "blocked.log");
        log.MaxMegabytes = 0;
        log.QueueCapacity = 4;
        log.LogLevel = LogLevel.Information;
        try
        {
            using (var blocked = File.Open(Path.Combine(root, "blocked.log"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                for (var index = 0; index < 4; index++)
                    log.Log(LogLevel.Information, null!, "accepted/" + index, null!);
                Assert.Equal(4, log.PendingCount);
                log.QueueCapacity = 2;
                log.Log(LogLevel.Information, null!, "over-budget", null!);
                Assert.Equal(4, log.PendingCount);
                Assert.Equal(1, log.DroppedCount);
                log.FileFormat = "recovered.log";
            }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            while (log.PendingCount != 0) await Task.Delay(10, timeout.Token);
            log.Log(LogLevel.Information, null!, "after-drain", null!);
            await log.SafeDisposeAsync();
            var messages = File.ReadAllLines(Path.Combine(root, "recovered.log")).Select(line => line.Split('\t')[3]);
            Assert.Equal(new[] { "accepted/0", "accepted/1", "accepted/2", "accepted/3", "after-drain" }, messages);
            Assert.Equal(0, log.PendingCount);
            Assert.Equal(1, log.DroppedCount);
        }
        finally
        {
            await log.SafeDisposeAsync();
            Directory.Delete(root, true);
        }
    }

    /// <summary>改前改后使用相同八千条负载和原有API，核对实际文件并测量全部生产、排空时间及累计分配。</summary>
    [Fact]
    [Trait("Category", "CapacityLoad")]
    public async Task FileLogLoad_WritesEveryMessage()
    {
        const int count = 8000;
        var root = Path.Combine(Path.GetTempPath(), nameof(TextFileLogCapacityTests), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        await using var log = TextFileLog.Create(root, "load.log");
        log.MaxMegabytes = 0;
        log.LogLevel = LogLevel.Information;
        try
        {
            var allocated = GC.GetTotalAllocatedBytes(false);
            var watch = Stopwatch.StartNew();
            await Task.WhenAll(Enumerable.Range(0, 4).Select(producer => Task.Run(() =>
            {
                for (var index = producer; index < count; index += 4)
                    log.Log(LogLevel.Information, null!, "load/" + index + "/" + new string('x', 128), null!);
            }, TestContext.Current.CancellationToken)));
            await log.SafeDisposeAsync();
            watch.Stop();
            var totalAllocated = GC.GetTotalAllocatedBytes(false) - allocated;
            var messages = File.ReadLines(Path.Combine(root, "load.log"))
                .Select(line => int.Parse(line.Split("load/", StringSplitOptions.None)[1].Split('/')[0], CultureInfo.InvariantCulture)).ToArray();
            Assert.Equal(Enumerable.Range(0, count), messages.Order());
            output.WriteLine("LOAD filelog count=" + count + " milliseconds=" + watch.Elapsed.TotalMilliseconds.ToString("F3", CultureInfo.InvariantCulture)
                + " allocated=" + totalAllocated);
        }
        finally
        {
            await log.SafeDisposeAsync();
            Directory.Delete(root, true);
        }
    }

    /// <summary>并发生产者共同使用精确容量，满载计数守恒且落盘后能重新接收。</summary>
    [Fact]
    public async Task ConcurrentOverflow_CountsRejectedAndRecoversAfterDrain()
    {
        const int capacity = 257;
        const int count = 4096;
        var root = Path.Combine(Path.GetTempPath(), nameof(TextFileLogCapacityTests), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        await using var log = TextFileLog.Create(root, "blocked.log");
        log.MaxMegabytes = 0;
        log.QueueCapacity = capacity;
        log.LogLevel = LogLevel.Information;
        try
        {
            using (var blocked = File.Open(Path.Combine(root, "blocked.log"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                await Task.WhenAll(Enumerable.Range(0, 8).Select(producer => Task.Run(() =>
                {
                    for (var index = producer; index < count; index += 8)
                        log.Log(LogLevel.Information, null!, "parallel/" + index, null!);
                }, TestContext.Current.CancellationToken)));
                Assert.Equal(capacity, log.PendingCount);
                Assert.Equal(count - capacity, log.DroppedCount);
                log.FileFormat = "recovered.log";
            }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            while (log.PendingCount != 0) await Task.Delay(10, timeout.Token);
            log.Log(LogLevel.Information, null!, "after-recovery", null!);
            await log.SafeDisposeAsync();
            var lines = File.ReadAllLines(Path.Combine(root, "recovered.log"));
            var received = lines.Where(line => line.Contains("parallel/", StringComparison.Ordinal)).ToArray();
            Assert.Equal(capacity, received.Length);
            Assert.Equal(capacity, received.Distinct().Count());
            Assert.Single(lines, line => line.EndsWith("after-recovery", StringComparison.Ordinal));
            Assert.Equal(0, log.PendingCount);
            Assert.Equal(count - capacity, log.DroppedCount);
        }
        finally
        {
            await log.SafeDisposeAsync();
            Directory.Delete(root, true);
        }
    }

    /// <summary>配置允许两万条积压时，不能仍被隐藏的一万六千条门槛截掉正常日志。</summary>
    [Fact]
    public async Task ConfiguredQueue_PreservesBurstAboveLegacyLimit()
    {
        const int count = 20000;
        var original = LoggerOptions.Current;
        var root = Path.Combine(Path.GetTempPath(), nameof(TextFileLogCapacityTests), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        TextFileLog? log = null;
        try
        {
            LoggerOptions.SetCurrent(JsonSerializer.Deserialize<LoggerOptions>("""
                {"LogQueueCapacity":30000,"LogFileFormat":"blocked.log","LogFileMaxMegabytes":0,"LogFileBackups":1}
                """)!);
            using (var blocked = File.Open(Path.Combine(root, "blocked.log"), FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                log = TextFileLog.Create(root);
                log.LogLevel = LogLevel.Information;
                for (var index = 0; index < count; index++)
                    log.Log(LogLevel.Information, null!, "burst/" + index, null!);
                log.FileFormat = "recovered.log";
            }
            await log.SafeDisposeAsync();
            var messages = File.ReadLines(Path.Combine(root, "recovered.log"))
                .Where(line => line.Contains("burst/", StringComparison.Ordinal))
                .Select(line => int.Parse(line[(line.LastIndexOf("burst/", StringComparison.Ordinal) + 6)..], System.Globalization.CultureInfo.InvariantCulture))
                .ToArray();
            Assert.Equal(Enumerable.Range(0, count), messages);
        }
        finally
        {
            if (log != null) await log.SafeDisposeAsync();
            LoggerOptions.SetCurrent(original);
            Directory.Delete(root, true);
        }
    }
}
