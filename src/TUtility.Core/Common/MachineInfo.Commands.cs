using System.Text;

namespace TUtility;

/// <summary>限定硬件查询子进程的时间和输出，超时、取消和输出超限均终止所属进程树。</summary>
public partial class MachineInfo
{
    /// <summary>单条硬件命令的最长执行时间，单位为毫秒。</summary>
    private const int HealthCommandTimeoutMs = 12_000;
    /// <summary>标准输出和错误输出各自允许的最大字符数。</summary>
    private const int HealthCommandOutputLimit = 1024 * 1024;

    /// <summary>身份初始化与健康采样使用相同的参数边界和 UTF-8 输出编码。</summary>
    private static ProcessStartInfo CreateHealthCommand(string file, string[] arguments)
    {
        var startInfo = new ProcessStartInfo(file)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);
        return startInfo;
    }

    /// <summary>身份初始化在调用线程取得硬件命令结果，避免同步等待异步采样任务。</summary>
    /// <remarks>部分设备工具用非零退出码报告健康告警，仍需保留其输出供调用方解析。</remarks>
    internal static (string? Output, HealthReadStatus Status) ReadHealthCommand(string file, string[] arguments, CancellationToken token)
    {
        try
        {
            var result = ProcessHelper.ExecuteRedirected(CreateHealthCommand(file, arguments), HealthCommandTimeoutMs, token, HealthCommandOutputLimit);
            if (result is not { } completed) return (null, HealthReadStatus.Failed);
            return (completed.Output, completed.ExitCode == 0 ? HealthReadStatus.Ok : HealthReadStatus.Failed);
        }
        catch (System.ComponentModel.Win32Exception exception) { return (null, exception.NativeErrorCode == 5 ? HealthReadStatus.Denied : HealthReadStatus.Unsupported); }
        catch (UnauthorizedAccessException) { return (null, HealthReadStatus.Denied); }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or InvalidOperationException) { return (null, HealthReadStatus.Failed); }
    }

    /// <summary>并行读取健康命令的两个管道。取消时先终止子进程，继承管道的后代不能延长采样等待。</summary>
    internal static async Task<(string? Output, HealthReadStatus Status)> ReadHealthCommandAsync(string file, string[] arguments, CancellationToken token)
    {
        using var process = new Process { StartInfo = CreateHealthCommand(file, arguments) };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(HealthCommandTimeoutMs);
        try
        {
            token.ThrowIfCancellationRequested();
            if (!process.Start()) return (null, HealthReadStatus.Failed);
            using var registration = timeout.Token.UnsafeRegister(static state => ProcessHelper.StopProcessTree((Process)state!), process);
            var stdout = ReadBoundedAsync(process.StandardOutput, timeout.Token, timeout.CancelAsync);
            var stderr = ReadBoundedAsync(process.StandardError, timeout.Token, timeout.CancelAsync);
            try
            {
                await Task.WhenAll(stdout, stderr, process.WaitForExitAsync(timeout.Token)).WaitAsync(timeout.Token).ConfigureAwait(false);
            }
            finally
            {
                if (!process.HasExited) ProcessHelper.StopProcessTree(process);
            }
            return (await stdout.ConfigureAwait(false), process.ExitCode == 0 ? HealthReadStatus.Ok : HealthReadStatus.Failed);
        }
        catch (System.ComponentModel.Win32Exception exception) { return (null, exception.NativeErrorCode == 5 ? HealthReadStatus.Denied : HealthReadStatus.Unsupported); }
        catch (UnauthorizedAccessException) { return (null, HealthReadStatus.Denied); }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or InvalidOperationException) { return (null, HealthReadStatus.Failed); }
    }

    /// <summary>每条流单独计算上限并在自己的读取完成后释放，调用者超时返回时不会提前关闭仍在读取的管道。</summary>
    private static async Task<string> ReadBoundedAsync(StreamReader reader, CancellationToken token, Func<Task> cancel)
    {
        using var stream = reader;
        var builder = new StringBuilder();
        var buffer = new char[4096];
        int count;
        while ((count = await stream.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) > 0)
        {
            if (builder.Length + count > HealthCommandOutputLimit)
            {
                await cancel().ConfigureAwait(false);
                throw new IOException("The hardware query output exceeds the supported limit.");
            }
            builder.Append(buffer, 0, count);
        }
        return builder.ToString();
    }
}
