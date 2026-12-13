using System.Collections.Concurrent;

using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>在多批相同类型的挂起点之间交错投递、取消和回收，并逐个检查请求身份。</summary>
public sealed class PooledContinuationStressTests
{
    /// <summary>多个登记方投递回调后抛错，由独立线程与之争用执行权；逐项核对先到者和最终结果。</summary>
    [Fact]
    public async Task RacingRegistrationAndDispatchCompleteEachRequestOnce()
    {
        const int count = 4096;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(45));
        var token = deadline.Token;
        var ambient = new AsyncLocal<int>();
        using var queue = new BlockingCollection<Action>();
        var workers = Enumerable.Range(0, 4).Select(_ => Task.Factory.StartNew(() =>
        {
            foreach (var dispatch in queue.GetConsumingEnumerable(token)) dispatch();
        }, token, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
        var calls = new int[count];
        var done = new int[count];
        var started = new int[count];
        var pending = new Task[count];
        var errors = new Exception[count];
        var ops = new PooledAwaitOperation[count];
        int won = 0, rejected = 0, freeWins = 0, freeRejections = 0;
        try
        {
            try
            {
                Parallel.For(0, count, new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = 8 }, i =>
                {
                    string builder = PooledContinuationMatrixTests.Builders[i % 5];
                    string path = (i / 5 % 3) switch { 0 => "Safe", 1 => "Critical", _ => "Post" };
                    int order = i / 15 % 8;
                    var failure = errors[i] = new InvalidOperationException();
                    int id = i + 1;
                    ambient.Value = id;
                    var op = ops[i] = new PooledAwaitOperation(path, callback =>
                    {
                        queue.Add(() =>
                        {
                            if (order == 0) WaitFor(ref started[i], token);
                            ambient.Value = -id;
                            callback();
                        }, token);
                        if (order == 1) WaitFor(ref calls[i], token);
                        throw failure;
                    }, () =>
                    {
                        if (ambient.Value != id) throw new InvalidOperationException($"Unexpected identity for {id}.");
                        Interlocked.Increment(ref done[i]);
                        return id;
                    })
                    { Resumed = () => Interlocked.Increment(ref calls[i]), ExpectedError = failure };
                    pending[i] = op.Start(builder);
                    Volatile.Write(ref started[i], 1);
                });
            }
            finally
            {
                queue.CompleteAdding();
                await Task.WhenAll(workers).WaitAsync(token);
            }
            for (int i = 0; i < count; i++)
            {
                int order = i / 15 % 8;
                var error = await Record.ExceptionAsync(() => pending[i].WaitAsync(token));
                if (error == null)
                {
                    won++;
                    if (order > 1) freeWins++;
                    Assert.NotEqual(0, order);
                    Assert.Equal(1, calls[i]);
                    Assert.Equal(1, done[i]);
                    if (pending[i] is Task<int> value) Assert.Equal(i + 1, await value);
                }
                else
                {
                    rejected++;
                    if (order > 1) freeRejections++;
                    Assert.NotEqual(1, order);
                    Assert.Same(errors[i], error);
                    Assert.Equal(0, calls[i]);
                    Assert.Equal(0, done[i]);
                }
            }
            Assert.Equal(count, won + rejected);
            TestContext.Current.TestOutputHelper!.WriteLine($"requests={count} resumed={won} rejected={rejected} freeResumed={freeWins} freeRejected={freeRejections}");
        }
        finally
        {
            foreach (var op in ops) op?.Dispose();
        }
    }

    /// <summary>强制两类已知顺序时，只等待对端的真实进度，并受整轮取消约束。</summary>
    private static void WaitFor(ref int signal, CancellationToken token)
    {
        var spin = new SpinWait();
        while (Volatile.Read(ref signal) == 0)
        {
            token.ThrowIfCancellationRequested();
            spin.SpinOnce();
        }
    }

    /// <summary>每批先挂起所有请求，再并行乱序恢复；上批失败登记持有的回调延迟到下批调用。</summary>
    [Theory]
    [InlineData(751)]
    [InlineData(2131)]
    [InlineData(9001)]
    public async Task MixedConcurrentOperationsKeepIdentityAndOutcome(int seed)
    {
        const int width = 512, rounds = 24;
        var random = new Random(seed);
        var ambient = new AsyncLocal<int>();
        var delayed = new List<Action>();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(45));
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = 16, CancellationToken = deadline.Token };
        for (int round = 0; round < rounds; round++)
        {
            var order = Enumerable.Range(0, width).ToArray();
            random.Shuffle(order);
            var resume = new Action?[width];
            var tails = new TaskCompletionSource[width];
            var work = new Task[width];
            var operations = new PooledAwaitOperation[width];
            var failures = new Exception?[width];
            var tokens = new CancellationTokenSource?[width];
            var entries = new int[width];
            var completions = new int[width];
            var builders = PooledContinuationMatrixTests.Builders;
            try
            {
                Parallel.ForEach(order, parallel, i =>
                {
                    int id = round * width + i + 1;
                    string builder = builders[id % builders.Length];
                    string path = (id / builders.Length % 3) switch { 0 => "Safe", 1 => "Critical", _ => "Post" };
                    int mode = id / 15 % 8;
                    tails[i] = new(TaskCreationOptions.RunContinuationsAsynchronously);
                    if (mode == 1)
                    {
                        tokens[i] = new CancellationTokenSource();
                        tokens[i]!.Cancel();
                        failures[i] = new OperationCanceledException(tokens[i]!.Token);
                    }
                    else if (mode is 2 or 3 or 4) failures[i] = new InvalidOperationException();
                    ambient.Value = id;
                    var op = new PooledAwaitOperation(path, callback =>
                    {
                        if (mode is 4 or 5) callback();
                        else resume[i] = callback;
                        if (mode is 3 or 4) throw failures[i]!;
                    }, () =>
                    {
                        if (ambient.Value != id) throw new InvalidOperationException($"Identity mismatch at {id}.");
                        Interlocked.Increment(ref completions[i]);
                        if (mode is 1 or 2) throw failures[i]!;
                        return id;
                    })
                    {
                        Tail = tails[i].Task,
                        Resumed = () => Interlocked.Increment(ref entries[i]),
                        ExpectedError = failures[i]
                    };
                    operations[i] = op;
                    work[i] = op.Start(builder);
                });
                Parallel.ForEach(delayed, parallel, callback => callback());
                delayed.Clear();
                random.Shuffle(order);
                Parallel.ForEach(order, parallel, i =>
                {
                    int mode = (round * width + i + 1) / 15 % 8;
                    ambient.Value = -1;
                    if (mode != 3) resume[i]?.Invoke();
                });
                random.Shuffle(order);
                Parallel.ForEach(order, parallel, i => tails[i].SetResult());
                foreach (int i in order)
                {
                    int id = round * width + i + 1;
                    int mode = id / 15 % 8;
                    string builder = builders[id % builders.Length];
                    var error = await Record.ExceptionAsync(() => work[i].WaitAsync(deadline.Token));
                    if (mode is 1 or 2 or 3)
                    {
                        if (mode == 1 && builder != "FireAndForget")
                        {
                            Assert.True(work[i].IsCanceled);
                            Assert.Equal(tokens[i]!.Token, Assert.IsAssignableFrom<OperationCanceledException>(error).CancellationToken);
                        }
                        else Assert.Same(failures[i], error);
                    }
                    else
                    {
                        Assert.Null(error);
                        if (work[i] is Task<int> value) Assert.Equal(id, await value);
                    }
                    if (mode == 3)
                    {
                        Assert.NotNull(resume[i]);
                        var late = resume[i]!;
                        delayed.Add(() =>
                        {
                            late();
                            Assert.Equal(0, entries[i]);
                            Assert.Equal(0, completions[i]);
                        });
                    }
                    Assert.Equal(mode == 3 ? 0 : 1, entries[i]);
                    Assert.Equal(mode == 3 ? 0 : 1, completions[i]);
                }
            }
            finally
            {
                foreach (var op in operations) op?.Dispose();
                foreach (var token in tokens) token?.Dispose();
            }
        }
        Parallel.ForEach(delayed, parallel, callback => callback());
    }
}
