using System.Diagnostics;
using System.Text;

namespace TUtility;

/// <summary>限定硬件查询子进程的时间和输出，超时、取消和输出超限均终止所属进程树。</summary>
public partial class MachineInfo
{
    /// <summary>参数通过 ArgumentList 传入；调用方只提供固定系统工具和经验证的设备标识。</summary>
    internal static async Task<(string? Output, HealthReadStatus Status)> ReadHealthCommandAsync(string file, string[] arguments, CancellationToken token)
    {
        using var process = new Process { StartInfo = new ProcessStartInfo(file) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8 } };
        foreach (var argument in arguments) process.StartInfo.ArgumentList.Add(argument);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        try
        {
            token.ThrowIfCancellationRequested();
            if (!process.Start()) return (null, HealthReadStatus.Failed);
            var stdout = ReadBoundedAsync(process.StandardOutput, timeout.Token, timeout.CancelAsync);
            var stderr = ReadBoundedAsync(process.StandardError, timeout.Token, timeout.CancelAsync);
            try
            {
                await Task.WhenAll(stdout, stderr, process.WaitForExitAsync(timeout.Token)).ConfigureAwait(false);
            }
            finally
            {
                try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
                catch (InvalidOperationException) { }
            }
            return (await stdout.ConfigureAwait(false), process.ExitCode == 0 ? HealthReadStatus.Ok : HealthReadStatus.Failed);
        }
        catch (System.ComponentModel.Win32Exception exception) { return (null, exception.NativeErrorCode == 5 ? HealthReadStatus.Denied : HealthReadStatus.Unsupported); }
        catch (UnauthorizedAccessException) { return (null, HealthReadStatus.Denied); }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or InvalidOperationException) { return (null, HealthReadStatus.Failed); }
    }

    /// <summary>每条输出流最多一 MiB，超限触发所属操作取消，不把子进程输出积累在内存中。</summary>
    private static async Task<string> ReadBoundedAsync(StreamReader reader, CancellationToken token, Func<Task> cancel)
    {
        var builder = new StringBuilder();
        var buffer = new char[4096];
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false)) > 0)
        {
            if (builder.Length + count > 1024 * 1024)
            {
                await cancel().ConfigureAwait(false);
                throw new IOException("The hardware query output exceeds the supported limit.");
            }
            builder.Append(buffer, 0, count);
        }
        return builder.ToString();
    }
}
