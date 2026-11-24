namespace TUtility;

/// <summary>
/// 同步调度任务。
/// </summary>
public class ScheduledSyncTask : SafetyDestructionDisposableObject, IScheduledTask, IScheduledIntIntervalTask
{
    /// <summary>间隔时间（毫秒）</summary>
    public int IntervalMS { get; }
    private readonly Action<object?, CancellationToken> _taskAction;
    private readonly CancellationToken _token;
    private TimerX? _timer;
    private object? _state;
    /// <summary>将任务执行异常交给调用方处理。</summary>
    private readonly Action<Exception>? _onError;
    /// <summary>执行周期</summary>
    public Int32 Period => _timer?.Period ?? 0;
    /// <summary>是否启用</summary>
    public bool Enable => _timer?.Disposed != false ? false : true;

    /// <summary>
    /// 初始化同步调度任务。
    /// </summary>
    /// <param name="interval">间隔时间（毫秒）。</param>
    /// <param name="taskFunc">任务函数。</param>
    /// <param name="state">状态对象。</param>
    /// <param name="onError">任务执行异常回调。</param>
    /// <param name="token">取消令牌。</param>
    public ScheduledSyncTask(int interval, Action<object?, CancellationToken> taskFunc, object? state, Action<Exception>? onError, CancellationToken token)
    {
        IntervalMS = interval;
        _onError = onError;
        _state = state;
        _taskAction = taskFunc;
        _token = token;
    }
    private bool Check()
    {
        if (_token.IsCancellationRequested)
        {
            Dispose();
            return true;
        }
        return false;
    }
    /// <summary>
    /// 启动任务。
    /// </summary>
    public void Start()
    {
        _timer?.Dispose();
        if (!Check())
            _timer = new TimerX(TimerCallback, _state, IntervalMS, IntervalMS, nameof(IScheduledTask)) { Async = true, Reentrant = false };
    }

    private void TimerCallback(object? state)
    {
        if (Check())
            return;

        Do(state);
    }

    private void Do(object? state)
    {
        try
        {
            _taskAction(state, _token);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            _onError?.Invoke(ex);
        }

    }

    /// <summary>
    /// 设置下一次触发时间。
    /// </summary>
    /// <param name="interval">间隔时间（毫秒）。</param>
    public void SetNext(int interval)
    {
        if (!Check())
            _timer?.SetNext(interval);
    }
    /// <summary>
    /// 更改定时器参数。
    /// </summary>
    /// <param name="dueTime">到期时间。</param>
    /// <param name="period">周期。</param>
    /// <returns>如果更改成功，则为 true；否则为 false。</returns>
    public bool Change(int dueTime, int period)
    {
        // 延迟触发下一次
        if (!Check())
            return _timer?.Change(dueTime, period) == true;

        return false;
    }
    /// <summary>
    /// 停止任务。
    /// </summary>
    public void Stop()
    {
        _timer?.SafeDispose();
        _timer = null;
    }

    /// <summary>
    /// 安全释放资源。
    /// </summary>
    /// <param name="disposing">是否正在释放。</param>
    protected override void SafetyDispose(bool disposing)
    {
        Stop();
    }
}
