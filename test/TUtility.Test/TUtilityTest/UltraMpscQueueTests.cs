using System.Collections.Concurrent;

using Xunit;

namespace TUtility.Test.CommonTest;

public class UltraMpscQueueTests
{
    /// <summary>首段与后续常规段大小不同时，交替查看、单取和批取仍保持顺序及计数。</summary>
    [Fact]
    public void DrainAcrossFirstAndRegularSegments_PreservesOrder()
    {
        var queue = new UltraMpscQueue<int>();
        for (var i = 0; i < 300; i++) queue.Enqueue(i);

        var first = new int[32];
        Assert.Equal(first.Length, queue.DrainArray(first));
        Assert.Equal(Enumerable.Range(0, 32), first);
        Assert.True(queue.TryPeek(out var peek));
        Assert.Equal(32, peek);
        Assert.True(queue.TryDequeue(out var next));
        Assert.Equal(peek, next);

        var remainder = new int[267];
        Assert.Equal(remainder.Length, queue.DrainSpan(remainder));
        Assert.Equal(Enumerable.Range(33, 267), remainder);
        Assert.True(queue.IsEmpty);
        Assert.False(queue.TryPeek(out _));
    }

    [Fact]
    public void UltraMpscQueue_SingleThread_EnqueueDequeue()
    {
        var queue = new UltraMpscQueue<int>();

        for (int i = 0; i < 100; i++)
        {
            queue.Enqueue(i);
        }

        for (int i = 0; i < 100; i++)
        {
            Assert.True(queue.TryDequeue(out var item));
            Assert.Equal(i, item);
        }

        Assert.False(queue.TryDequeue(out _));
    }

    [Fact]
    public async Task UltraMpscQueue_MultipleProducers_AllDataConsumed()
    {
        const int producerCount = 8;
        const int itemsPerProducer = 5000;
        const int totalItems = producerCount * itemsPerProducer;

        var queue = new UltraMpscQueue<int>();
        var countdown = new CountdownEvent(producerCount);
        var startSignal = new ManualResetEventSlim(false);

        var producerTasks = new Task[producerCount];
        for (int p = 0; p < producerCount; p++)
        {
            int producerId = p;
            producerTasks[p] = Task.Run(() =>
            {
                startSignal.Wait();
                for (int i = 0; i < itemsPerProducer; i++)
                {
                    queue.Enqueue(producerId * itemsPerProducer + i);
                }
                countdown.Signal();
            }, TestContext.Current.CancellationToken);
        }

        var consumedCount = 0L;
        var consumerFinished = new ManualResetEventSlim(false);

        var consumerTask = Task.Run(() =>
        {
            startSignal.Wait();
            while (true)
            {
                if (queue.TryDequeue(out _))
                {
                    Interlocked.Increment(ref consumedCount);
                }
                else if (countdown.IsSet && queue.IsEmpty)
                {
                    break;
                }
                else
                {
                    Thread.SpinWait(100);
                }
            }
            consumerFinished.Set();
        }, TestContext.Current.CancellationToken);

        startSignal.Set();

        await Task.WhenAll(producerTasks);
        consumerFinished.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.True(consumerFinished.IsSet, "Consumer did not finish in time");
        Assert.Equal(totalItems, consumedCount);
    }

    [Fact]
    public async Task UltraMpscQueue_DrainSpan_MultipleProducers()
    {
        const int producerCount = 4;
        const int itemsPerProducer = 1000;
        const int totalItems = producerCount * itemsPerProducer;

        var queue = new UltraMpscQueue<int>();
        var startSignal = new ManualResetEventSlim(false);

        var producerTasks = new Task[producerCount];
        for (int p = 0; p < producerCount; p++)
        {
            int producerId = p;
            producerTasks[p] = Task.Run(() =>
            {
                startSignal.Wait();
                for (int i = 0; i < itemsPerProducer; i++)
                {
                    queue.Enqueue(producerId * itemsPerProducer + i);
                }
            }, TestContext.Current.CancellationToken);
        }

        var allConsumed = new List<int>(totalItems);
        var consumedCount = 0L;
        var buffer = new int[100];

        var consumerTask = Task.Run(() =>
        {
            startSignal.Wait();
            while (Interlocked.Read(ref consumedCount) < totalItems)
            {
                int drained = queue.DrainSpan(buffer);
                if (drained > 0)
                {
                    for (int i = 0; i < drained; i++)
                    {
                        allConsumed.Add(buffer[i]);
                    }
                    Interlocked.Add(ref consumedCount, drained);
                }
                else
                {
                    Thread.SpinWait(100);
                }
            }
        }, TestContext.Current.CancellationToken);

        startSignal.Set();

        await Task.WhenAll(producerTasks);
        await consumerTask.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.Equal(totalItems, allConsumed.Count);

        var consumedSet = new HashSet<int>(allConsumed);
        Assert.Equal(totalItems, consumedSet.Count);
    }

    [Fact]
    public async Task UltraMpscQueue_HighContention_NoExceptions()
    {
        const int producerCount = 16;
        const int itemsPerProducer = 1000;

        var queue = new UltraMpscQueue<int>();
        var exceptions = new ConcurrentBag<Exception>();
        var startSignal = new ManualResetEventSlim(false);

        var producerTasks = new Task[producerCount];
        for (int p = 0; p < producerCount; p++)
        {
            int producerId = p;
            producerTasks[p] = Task.Run(() =>
            {
                try
                {
                    startSignal.Wait();
                    var random = new Random(producerId);
                    for (int i = 0; i < itemsPerProducer; i++)
                    {
                        queue.Enqueue(i);
                        if (random.Next(10) == 0)
                            Thread.SpinWait(random.Next(100));
                    }
                }
                catch (Exception ex)
                {
                    exceptions.Add(ex);
                }
            }, TestContext.Current.CancellationToken);
        }

        var consumedCount = 0L;
        var consumerTask = Task.Run(() =>
        {
            try
            {
                startSignal.Wait();
                while (Interlocked.Read(ref consumedCount) < producerCount * itemsPerProducer)
                {
                    if (queue.TryDequeue(out _))
                    {
                        Interlocked.Increment(ref consumedCount);
                    }
                    else
                    {
                        Thread.SpinWait(50);
                    }
                }
            }
            catch (Exception ex)
            {
                exceptions.Add(ex);
            }
        }, TestContext.Current.CancellationToken);

        startSignal.Set();

        await Task.WhenAll(producerTasks);
        await consumerTask.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.Empty(exceptions);
        Assert.Equal(producerCount * itemsPerProducer, consumedCount);
    }

    [Fact]
    public void UltraMpscQueue_TryPeek_DoesNotRemove()
    {
        var queue = new UltraMpscQueue<int>();

        queue.Enqueue(1);
        queue.Enqueue(2);

        Assert.True(queue.TryPeek(out var item));
        Assert.Equal(1, item);

        Assert.True(queue.TryDequeue(out item));
        Assert.Equal(1, item);

        Assert.True(queue.TryDequeue(out item));
        Assert.Equal(2, item);

        Assert.False(queue.TryPeek(out _));
    }

    [Fact]
    public void UltraMpscQueue_CountEstimate_Accurate()
    {
        var queue = new UltraMpscQueue<int>();

        Assert.True(queue.IsEmpty);
        Assert.Equal(0, queue.Count);

        for (int i = 0; i < 100; i++)
        {
            queue.Enqueue(i);
        }

        Assert.Equal(100, queue.Count);

        queue.TryDequeue(out _);
        queue.TryDequeue(out _);

        Assert.Equal(98, queue.Count);
    }

    [Fact]
    public async Task UltraMpscQueue_WaitDequeue_WorksCorrectly()
    {
        var queue = new UltraMpscQueue<int>();
        var result = new List<int>();

        var producerTask = Task.Run(async () =>
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
            for (int i = 0; i < 10; i++)
            {
                queue.Enqueue(i);
                await Task.Delay(10);
            }
        }, TestContext.Current.CancellationToken);

        for (int i = 0; i < 10; i++)
        {
            Assert.True(queue.WaitDequeue(out var item, 1000));
            result.Add(item);
        }

        await producerTask.WaitAsync(CancellationToken.None);
        Assert.Equal(10, result.Count);
    }

    [Fact]
    public void UltraMpscQueue_SegmentTransition_WorksCorrectly()
    {
        const int segmentSize = 256;
        const int itemCount = segmentSize * 3 + 50;

        var queue = new UltraMpscQueue<int>();

        for (int i = 0; i < itemCount; i++)
        {
            queue.Enqueue(i);
        }

        for (int i = 0; i < itemCount; i++)
        {
            Assert.True(queue.TryDequeue(out var item), $"Failed at index {i}");
            Assert.Equal(i, item);
        }

        Assert.False(queue.TryDequeue(out _));
    }

    /// <summary>
    /// 验证多个批次跨越分段边界时，底层数组归还并重新租用后仍保持顺序与发布状态正确。
    /// </summary>
    [Fact]
    public void UltraMpscQueue_SegmentReuse_MultipleWavesRemainOrdered()
    {
        const int segmentSize = 256;
        const int waveCount = 32;
        const int itemsPerWave = segmentSize * 4;

        var queue = new UltraMpscQueue<int>();

        for (int wave = 0; wave < waveCount; wave++)
        {
            int firstValue = wave * itemsPerWave;
            for (int i = 0; i < itemsPerWave; i++)
            {
                queue.Enqueue(firstValue + i);
            }

            for (int i = 0; i < itemsPerWave; i++)
            {
                Assert.True(queue.TryDequeue(out var item));
                Assert.Equal(firstValue + i, item);
            }

            Assert.False(queue.TryDequeue(out _));
            Assert.True(queue.IsEmpty);
        }
    }

    [Fact]
    public void UltraMpscQueue_StressTest_ManyProducers()
    {
        const int producerCount = 32;
        const int itemsPerProducer = 2000;
        const int totalItems = producerCount * itemsPerProducer;

        var queue = new UltraMpscQueue<int>();
        var startSignal = new ManualResetEventSlim(false);
        var producerFinished = new CountdownEvent(producerCount);

        for (int p = 0; p < producerCount; p++)
        {
            int producerId = p;
            Task.Run(() =>
            {
                startSignal.Wait();
                for (int i = 0; i < itemsPerProducer; i++)
                {
                    queue.Enqueue(producerId * itemsPerProducer + i);
                }
                producerFinished.Signal();
            }, TestContext.Current.CancellationToken);
        }

        var consumedValues = new ConcurrentBag<int>();

        startSignal.Set();

        while (!producerFinished.IsSet || !queue.IsEmpty)
        {
            if (queue.TryDequeue(out var item))
            {
                consumedValues.Add(item);
            }
            else
            {
                Thread.SpinWait(100);
            }
        }

        while (queue.TryDequeue(out var item))
        {
            consumedValues.Add(item);
        }

        Assert.Equal(totalItems, consumedValues.Count);

        var uniqueValues = new HashSet<int>(consumedValues);
        Assert.Equal(totalItems, uniqueValues.Count);
    }
}
