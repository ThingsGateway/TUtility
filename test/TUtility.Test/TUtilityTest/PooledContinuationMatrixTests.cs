using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>对同一组可观察行为逐一验证每种池化构建器和登记入口。</summary>
public sealed class PooledContinuationMatrixTests
{
    /// <summary>所有公开的池化异步返回类型。</summary>
    internal static readonly string[] Builders = ["Task", "TaskT", "ValueTask", "ValueTaskT", "FireAndForget"];
    /// <summary>五种业务结果，取消单独区分令牌的身份和当前状态。</summary>
    public static TheoryData<string, string, string> Outcomes()
    {
        var rows = new TheoryData<string, string, string>();
        foreach (var builder in Builders)
            foreach (var path in new[] { "Completed", "Safe", "Critical", "Post" })
                foreach (var result in new[] { "success", "fault", "canceled", "unsignaled", "default-token" })
                    rows.Add(builder, path, result);
        return rows;
    }

    /// <summary>当前登记方可能正常返回、提前失败、持有迟到回调，或在回调开始后失败。</summary>
    public static TheoryData<string, string, string> Registrations()
    {
        var rows = new TheoryData<string, string, string>();
        foreach (var builder in Builders)
            foreach (var path in new[] { "Safe", "Critical", "Post" })
                foreach (var timing in new[] { "inline", "deferred", "reject", "retain-reject", "inline-reject", "resuspend-reject", "overlap-reject" })
                    rows.Add(builder, path, timing);
        return rows;
    }

    /// <summary>验证同步或恢复后的结果值、故障对象、取消状态及令牌；后台返回类型使用真实异常事件。</summary>
    [Theory]
    [MemberData(nameof(Outcomes))]
    public async Task CompletionPreservesOutcome(string builder, string path, string result)
    {
        using var source = new CancellationTokenSource();
        if (result == "canceled") source.Cancel();
        var token = result == "default-token" ? CancellationToken.None : source.Token;
        Exception? failure = result switch
        {
            "success" => null,
            "fault" => new InvalidOperationException(),
            _ => new OperationCanceledException(token)
        };
        int finished = 0;
        Action? resume = null;
        using var operation = new PooledAwaitOperation(path, callback => resume = callback, () =>
        {
            Interlocked.Increment(ref finished);
            if (failure != null) throw failure;
            return 73;
        })
        { ExpectedError = failure };
        var task = operation.Start(builder);
        if (path == "Completed") Assert.Null(resume);
        else
        {
            Assert.False(task.IsCompleted);
            Assert.NotNull(resume);
            resume();
        }
        var error = await Record.ExceptionAsync(() => task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.Equal(1, finished);
        if (failure is null)
        {
            Assert.Null(error);
            Assert.True(task.IsCompletedSuccessfully);
            if (task is Task<int> value) Assert.Equal(73, await value);
        }
        else if (builder == "FireAndForget" || failure is not OperationCanceledException)
        {
            Assert.Same(failure, error);
            if (builder != "FireAndForget") Assert.True(task.IsFaulted);
        }
        else
        {
            var canceled = Assert.IsAssignableFrom<OperationCanceledException>(error);
            Assert.True(task.IsCanceled);
            Assert.Equal(token, canceled.CancellationToken);
            Assert.Same(failure, canceled);
        }
    }

    /// <summary>用独立调度器和无流动线程池实测 Task.Yield 的投递目标、恢复身份及抑制标志。</summary>
    [Theory]
    [MemberData(nameof(DispatchCases))]
    public async Task YieldDispatchMatchesNativeTask(string builder, string target, bool suppress)
    {
        var scheduler = new PooledManualTaskScheduler();
        var ambient = new AsyncLocal<string?> { Value = "origin" };
        var timeout = TimeSpan.FromSeconds(10);
        var token = TestContext.Current.CancellationToken;
        var sentinel = new InvalidOperationException();
        (string? Value, bool Suppressed, bool Scheduled)? actual = null, expected = null;
        Action? post = null;
        using var op = new PooledAwaitOperation(target == "Post" ? "Post" : "Yield",
            callback => post = callback, () => { actual = Observe(); return 1; })
        { ExpectedError = sentinel };

        (string?, bool, bool) Observe() => (ambient.Value, ExecutionContext.IsFlowSuppressed(), TaskScheduler.Current == scheduler);
        async Task Native()
        {
            await Task.Yield();
            expected = Observe();
        }

        Task Start(Func<Task> launch)
        {
            var old = SynchronizationContext.Current;
            try
            {
                SynchronizationContext.SetSynchronizationContext(target == "Post" ? new PooledAwaitOperation.PostingContext(cb => post = cb) : null);
                if (!suppress) return launch();
                using (ExecutionContext.SuppressFlow()) return launch();
            }
            finally { SynchronizationContext.SetSynchronizationContext(old); }
        }

        async Task Dispatch(Func<Task> launch)
        {
            ambient.Value = "origin";
            Task task;
            if (target is "Scheduler" or "Reject")
            {
                var outer = Task.Factory.StartNew(() =>
                {
                    if (target == "Reject") scheduler.Rejection = sentinel;
                    return Start(launch);
                }, token, TaskCreationOptions.None, scheduler);
                Assert.True(scheduler.RunNext());
                task = await outer;
                scheduler.Rejection = null;
                if (target == "Scheduler") Assert.True(scheduler.RunNext());
            }
            else task = Start(launch);
            if (target == "Post")
            {
                ambient.Value = "dispatcher";
                Assert.NotNull(post);
                post();
                post = null;
            }
            await task.WaitAsync(timeout, token);
        }

        if (target == "Reject")
        {
            var error = await Assert.ThrowsAsync<TaskSchedulerException>(() => Dispatch(() => op.Start(builder)));
            Assert.Same(sentinel, error.InnerException);
            Assert.Null(actual);
            return;
        }
        await Dispatch(Native);
        await Dispatch(() => op.Start(builder));
        Assert.NotNull(expected);
        Assert.NotNull(actual);
        Assert.Equal(expected, actual);
        Assert.Equal(target == "Scheduler", actual.Value.Scheduled);
        if (!suppress) Assert.Equal("origin", actual.Value.Value);
        if (target == "Scheduler") Assert.Equal(4, scheduler.Queued);
    }

    /// <summary>覆盖三种投递目标及拒绝队列，在流动开启和抑制时分别验证。</summary>
    public static TheoryData<string, string, bool> DispatchCases()
    {
        var rows = new TheoryData<string, string, bool>();
        foreach (var builder in Builders)
            foreach (var target in new[] { "Pool", "Post", "Scheduler", "Reject" })
                foreach (bool suppress in new[] { false, true }) rows.Add(builder, target, suppress);
        return rows;
    }

    /// <summary>让登记失败与续接执行按指定顺序发生，验证唯一完成方及第二个挂起点。</summary>
    /// <remarks>交叠场景的登记线程同步等待续接进入，使用独立线程避免共享线程池排队改变交叠顺序。</remarks>
    [Theory]
    [MemberData(nameof(Registrations))]
    public async Task RegistrationHasOneCompletion(string builder, string path, string timing)
    {
        var token = TestContext.Current.CancellationToken;
        var timeout = TimeSpan.FromSeconds(10);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var tail = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new InvalidOperationException();
        int registered = 0, resumed = 0, finished = 0;
        Action? late = null;
        Task? worker = null;
        using var operation = new PooledAwaitOperation(path, callback =>
        {
            Interlocked.Increment(ref registered);
            switch (timing)
            {
                case "inline": callback(); return;
                case "deferred": late = callback; return;
                case "reject": throw failure;
                case "retain-reject": late = callback; throw failure;
                case "inline-reject":
                case "resuspend-reject": callback(); throw failure;
                case "overlap-reject":
                    worker = Task.Factory.StartNew(callback, token, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                    if (!entered.Wait(timeout, token)) throw new TimeoutException();
                    throw failure;
                default: throw new ArgumentOutOfRangeException(nameof(timing));
            }
        }, () => Interlocked.Increment(ref finished))
        {
            Resumed = () =>
            {
                Interlocked.Increment(ref resumed);
                if (timing != "overlap-reject") return;
                entered.Set();
                if (!release.Wait(timeout, token)) throw new TimeoutException();
            },
            Tail = timing == "resuspend-reject" ? tail.Task : Task.CompletedTask,
            ExpectedError = failure
        };
        var task = operation.Start(builder);
        bool completedAtReturn = task.IsCompleted;
        release.Set();
        tail.SetResult();
        late?.Invoke();
        if (worker != null) await worker.WaitAsync(timeout, token);
        var error = await Record.ExceptionAsync(() => task.WaitAsync(timeout, token));
        bool rejected = timing is "reject" or "retain-reject";
        Assert.Equal(1, registered);
        Assert.Equal(rejected ? 0 : 1, resumed);
        Assert.Equal(rejected ? 0 : 1, finished);
        Assert.Equal(timing is "inline" or "inline-reject" or "reject" or "retain-reject", completedAtReturn);
        if (rejected) Assert.Same(failure, error);
        else Assert.Null(error);
    }
}
