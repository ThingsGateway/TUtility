using System.Collections.Concurrent;

using Xunit;

namespace TUtility.IdInitialization.Test;

/// <summary>在没有其他取号调用的独立测试进程中验证共享生成器首次发布。</summary>
public sealed class ColdStartIdTests
{
    /// <summary>同步起跑的首次并发取号必须始终使用同一序列，不能产生会破坏数据库主键的重复标识。</summary>
    [Fact]
    public void ConcurrentFirstUseProducesUniqueIdentifiers()
    {
        Assert.Null(YitIdHelper.IdGenInstance);
        const int workers = 16;
        const int perWorker = 4096;
        using var start = new Barrier(workers + 1);
        var identifiers = new ConcurrentBag<long>();
        var failures = new ConcurrentQueue<Exception>();
        var threads = Enumerable.Range(0, workers).Select(_ => new Thread(Generate) { IsBackground = true }).ToArray();
        foreach (var thread in threads) thread.Start();
        var startedTogether = start.SignalAndWait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        var allJoined = true;
        foreach (var thread in threads)
            allJoined &= thread.Join(TimeSpan.FromSeconds(20));
        Assert.True(startedTogether);
        Assert.True(allJoined);
        Assert.Empty(failures);
        Assert.Equal(workers * perWorker, identifiers.Count);
        Assert.Equal(identifiers.Count, identifiers.Distinct().Count());
        Assert.All(identifiers, id => Assert.True(id > 0));

        /// <summary>只通过公开入口触发首次初始化，不反射重置或替换全局生成器。</summary>
        void Generate()
        {
            try
            {
                if (!start.SignalAndWait(TimeSpan.FromSeconds(10)))
                    throw new TimeoutException("并发取号同步起跑超时");
                for (var index = 0; index < perWorker; index++)
                    identifiers.Add(CommonUtils.GetSingleId());
            }
            catch (Exception exception)
            {
                failures.Enqueue(exception);
            }
        }
    }
}
