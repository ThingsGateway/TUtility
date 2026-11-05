using System.Threading.Tasks.Sources;

namespace TUtility.Test.CommonTest;

/// <summary>记录已完成值任务是否真正消费结果，直接覆盖跳过 GetResult 导致的资源与异常遗漏。</summary>
internal sealed class TimerResultSource : IValueTaskSource
{
    /// <summary>使用标准完成源提供完成、故障和取消状态。</summary>
    private ManualResetValueTaskSourceCore<bool> _source;
    /// <summary>通过结构化完成信号同步测试，不依赖日志文案或反射状态。</summary>
    private readonly TaskCompletionSource _consumed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>在定时器读取之前完成源，覆盖同步完成分支。</summary>
    internal TimerResultSource(int outcome)
    {
        _source.RunContinuationsAsynchronously = true;
        if (outcome == 0) _source.SetResult(true);
        else _source.SetException(outcome == 1 ? new InvalidOperationException("模拟已完成回调失败。") : new OperationCanceledException());
    }

    /// <summary>提供单次消费的任务，令牌由完成源生成。</summary>
    internal ValueTask Task => new(this, _source.Version);
    /// <summary>只有调用 GetResult 后才完成，完成状态查询本身不会触发信号。</summary>
    internal Task Consumed => _consumed.Task;

    /// <summary>保留原始成功、故障和取消语义，同时记录消费结束。</summary>
    public void GetResult(short token)
    {
        try
        {
            _source.GetResult(token);
        }
        finally
        {
            _consumed.TrySetResult();
        }
    }

    /// <summary>状态查询只转发完成源，不将查询视作结果消费。</summary>
    public ValueTaskSourceStatus GetStatus(short token) => _source.GetStatus(token);

    /// <summary>非同步完成时遵循标准值任务的延续注册契约。</summary>
    public void OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
        => _source.OnCompleted(continuation, state, token, flags);
}
