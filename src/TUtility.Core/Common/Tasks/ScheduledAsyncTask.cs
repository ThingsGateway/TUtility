using TUtility.PooledAwait;

namespace TUtility;

/// <summary>
/// 异步调度任务。
/// </summary>
public class ScheduledAsyncTask : SafetyDestructionDisposableObject, IScheduledTask, IScheduledIntIntervalTask
{
    /// <summary>间隔时间（毫秒）</summary>
    public int IntervalMS { get; }
    private readonly Func<object?, CancellationToken, Task>? _taskFunc;
    private readonly Func<object?, CancellationToken, ValueTask>? _valueTaskFunc;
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
    /// 初始化异步调度任务。
    /// </summary>
    /// <param name="interval">间隔时间（毫秒）。</param>
    /// <param name="taskFunc">任务函数。</param>
    /// <param name="state">状态对象。</param>
    /// <param name="onError">任务执行异常回调。</param>
    /// <param name="token">取消令牌。</param>
    public ScheduledAsyncTask(int interval, Func<object?, CancellationToken, ValueTask> taskFunc, object? state, Action<Exception>? onError, CancellationToken token)
    {
        IntervalMS = interval;
        _onError = onError;
        _state = state;
        _valueTaskFunc = taskFunc;
        _token = token;
    }

    /// <summary>
    /// 初始化异步调度任务。
    /// </summary>
    /// <param name="interval">间隔时间（毫秒）。</param>
    /// <param name="taskFunc">任务函数。</param>
    /// <param name="state">状态对象。</param>
    /// <param name="onError">任务执行异常回调。</param>
    /// <param name="token">取消令牌。</param>
    public ScheduledAsyncTask(int interval, Func<object?, CancellationToken, Task> taskFunc, object? state, Action<Exception>? onError, CancellationToken token)
    {
        IntervalMS = interval;
        _onError = onError;
        _state = state;
        _taskFunc = taskFunc;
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

    private readonly static int HighMax = Math.Max(Environment.ProcessorCount / 2, 1); // 允许的最大序号
    private static int _highIndex;
    private static string NextHighName()
    {
        var v = Interlocked.Increment(ref _highIndex);

        // 映射到 1..HighMax
        var index = (v - 1) % HighMax + 1;

        return $"{nameof(IScheduledTask)}High{index}";
    }

    /// <summary>
    /// 启动任务。
    /// </summary>
    public void Start()
    {
        _timer?.Dispose();
        if (!Check())
        {
            if (IntervalMS < 1000)
            {
                _timer = new TimerX(DoAsync, _state, IntervalMS, IntervalMS, NextHighName()) { Async = true, Reentrant = false };
            }
            else
            {
                _timer = new TimerX(DoAsync, _state, IntervalMS, IntervalMS, nameof(IScheduledTask)) { Async = true, Reentrant = false };
            }
        }

    }

    private ValueTask DoAsync(object? state)
    {
        return DoAsync(this, state);
        static async PooledValueTask DoAsync(ScheduledAsyncTask @this, object? state)
        {
            if (@this.Check())
                return;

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
