using System.Collections.Concurrent;

namespace TUtility.Test.CommonTest;

/// <summary>由用例逐次派发任务，以检查主动让出选择的调度器及其拒绝登记行为。</summary>
internal sealed class PooledManualTaskScheduler : TaskScheduler
{
    /// <summary>每次投递均保留到用例显式执行。</summary>
    private readonly ConcurrentQueue<Task> _pending = new();
    /// <summary>允许在接收指定投递时拒绝任务。</summary>
    internal Exception? Rejection { get; set; }
    /// <summary>统计实际投递，排除直接在线程池恢复的情况。</summary>
    internal int Queued { get; private set; }
    /// <summary>阻止调用方在调度器之外内联执行。</summary>
    protected override bool TryExecuteTaskInline(Task task, bool previouslyQueued) => false;
    /// <summary>提供当前等待任务的快照。</summary>
    protected override IEnumerable<Task> GetScheduledTasks() => _pending.ToArray();
    /// <summary>按当前策略登记任务或上报拒绝。</summary>
    protected override void QueueTask(Task task)
    {
        Queued++;
        if (Rejection is { } error) throw error;
        _pending.Enqueue(task);
    }
    /// <summary>执行已入队的一个任务并返回是否成功。</summary>
    internal bool RunNext() => _pending.TryDequeue(out var task) && TryExecuteTask(task);
}
