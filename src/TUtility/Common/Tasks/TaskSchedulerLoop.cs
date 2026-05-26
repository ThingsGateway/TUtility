namespace TUtility;

/// <summary>
/// 任务调度循环。管理多个调度任务的启动和停止。
/// </summary>
public class TaskSchedulerLoop
{
    private readonly List<IScheduledTask> _tasks;

    /// <summary>
    /// 初始化任务调度循环。
    /// </summary>
    /// <param name="tasks">调度任务列表。</param>
    public TaskSchedulerLoop(List<IScheduledTask> tasks)
    {
        _tasks = tasks;
    }
    /// <summary>
    /// 获取任务数量。
    /// </summary>
    /// <returns>任务数量。</returns>
    public int Count()
    {
        return _tasks.Count;
    }

    /// <summary>
    /// 启动所有任务。
    /// </summary>
    public void Start()
    {
        foreach (var task in _tasks)
        {
            task.Start();
        }
    }
    /// <summary>是否已停止</summary>
    public bool Stopped => _tasks.All(task => !task.Enable);
    /// <summary>
    /// 停止所有任务。
    /// </summary>
    public void Stop()
    {
        foreach (var task in _tasks)
        {
            task.Stop();
        }
    }

    /// <summary>
    /// 添加任务。
    /// </summary>
    /// <param name="task">调度任务。</param>
    public void Add(IScheduledTask task)
    {
        _tasks.Add(task);
    }
    /// <summary>
    /// 移除任务。
    /// </summary>
    /// <param name="task">调度任务。</param>
    public void Remove(IScheduledTask task)
    {
        _tasks.Remove(task);
    }
}
