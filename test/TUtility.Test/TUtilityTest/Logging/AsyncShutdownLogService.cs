using Microsoft.Extensions.Logging;

namespace TUtility.Test.CommonTest;

/// <summary>模拟必须等待异步退出并在释放末尾记录结果的宿主业务服务。</summary>
internal sealed class AsyncShutdownLogService(ILogger log) : IAsyncDisposable
{
    /// <summary>供测试确认日志写入和异步清理已真正完成。</summary>
    public bool Disposed { get; private set; }

    /// <summary>跨过异步边界后记录收尾结果，验证日志器活到依赖清理结束。</summary>
    public async ValueTask DisposeAsync()
    {
        await Task.Yield();
        log.LogSource(LogLevel.Information, nameof(AsyncShutdownLogService), "async-shutdown-completed");
        Disposed = true;
    }
}
