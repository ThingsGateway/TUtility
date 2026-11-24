using TUtility.PooledAwait;

namespace TUtility;

/// <summary>
/// Cron 表达式调度任务。
/// </summary>
public class CronScheduledTask : SafetyDestructionDisposableObject, IScheduledTask
{

    private string _interval;
    private readonly Func<object?, CancellationToken, Task>? _taskFunc;
    private readonly Func<object?, CancellationToken, ValueTask>? _valueTaskFunc;
    private readonly Action<object?, CancellationToken>? _taskAction;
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
    /// 初始化 Cron 表达式调度任务。
    /// </summary>
    /// <param name="interval">Cron 表达式。</param>
    /// <param name="taskFunc">任务函数。</param>
    /// <param name="state">状态对象。</param>
    /// <param name="onError">任务执行异常回调。</param>
    /// <param name="token">取消令牌。</param>
    public CronScheduledTask(string interval, Func<object?, CancellationToken, Task> taskFunc, object? state, Action<Exception>? onError, CancellationToken token)
    {
        _interval = interval;
        _onError = onError;
        _state = state;
        _taskFunc = taskFunc;
        _token = token;
    }

    /// <summary>
    /// 初始化 Cron 表达式调度任务。
    /// </summary>
    /// <param name="interval">Cron 表达式。</param>
    /// <param name="taskFunc">任务函数。</param>
    /// <param name="state">状态对象。</param>
    /// <param name="onError">任务执行异常回调。</param>
    /// <param name="token">取消令牌。</param>
    public CronScheduledTask(string interval, Func<object?, CancellationToken, ValueTask> taskFunc, object? state, Action<Exception>? onError, CancellationToken token)
    {
        _interval = interval;
        _onError = onError;
        _state = state;
        _valueTaskFunc = taskFunc;
        _token = token;
    }



    /// <summary>
    /// 初始化 Cron 表达式调度任务。
    /// </summary>
    /// <param name="interval">Cron 表达式。</param>
    /// <param name="taskAction">任务操作。</param>
    /// <param name="state">状态对象。</param>
    /// <param name="onError">任务执行异常回调。</param>
    /// <param name="token">取消令牌。</param>
    public CronScheduledTask(string interval, Action<object?, CancellationToken> taskAction, object? state, Action<Exception>? onError, CancellationToken token)
    {
        _interval = interval;
        _onError = onError;
        _state = state;
        _taskAction = taskAction;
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
        if (Check()) return;
        if (_taskAction != null)
            _timer = new TimerX(TimerCallback, _state, _interval, nameof(IScheduledTask)) { Async = true, Reentrant = false };
        else if (_taskFunc != null || _valueTaskFunc != null)
            _timer = new TimerX(TimerCallbackAsync, _state, _interval, nameof(IScheduledTask)) { Async = true, Reentrant = false };
    }

    private ValueTask TimerCallbackAsync(object? state)
    {
        return TimerCallbackAsync(this, state);
        static async PooledValueTask TimerCallbackAsync(CronScheduledTask @this, object? state)
        {
            if (@this.Check()) return;
            if (@this._taskFunc == null && @this._valueTaskFunc == null)
            {
                @this.Dispose();
                return;
            }

            try
            {
                if (@this._taskFunc != null)
                    await @this._taskFunc(state, @this._token).ConfigureAwait(false);
                else if (@this._valueTaskFunc != null)
                    await @this._valueTaskFunc(state, @this._token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                @this._onError?.Invoke(ex);
            }

        }
    }

    private void TimerCallback(object? state)
    {
        if (Check()) return;
        if (_taskAction == null)
        {
            Dispose();
            return;
        }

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
    /// <param name="disposing">是否释放。</param>
    protected override void SafetyDispose(bool disposing)
    {
        Stop();
    }
}
