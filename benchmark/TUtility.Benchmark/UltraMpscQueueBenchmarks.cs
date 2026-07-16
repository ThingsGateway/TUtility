using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Order;

namespace TUtility.Benchmark;

/// <summary>
/// 在积压、往返、分段复用和多生产者场景下比较优化前后队列的吞吐与托管内存分配。
/// </summary>
[MemoryDiagnoser]
[ThreadingDiagnoser]
[CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[Orderer(SummaryOrderPolicy.Method)]
[SimpleJob(warmupCount: 3, iterationCount: 10)]
public class UltraMpscQueueBenchmarks
{
    /// <summary>分段复用场景在单次调用内重复处理的批次数。</summary>
    const int WaveCount = 64;

    /// <summary>每个基准调用处理的元素总数，固定为分段容量的整数倍。</summary>
    [Params(65_536)]
    public int ItemCount { get; set; }

    /// <summary>多生产者基准并行运行的生产者数量。</summary>
    [Params(8)]
    public int ProducerCount { get; set; }

    /// <summary>
    /// 提前扩充线程池工作线程，减少首次调度对多生产者测量的干扰。
    /// </summary>
    [GlobalSetup]
    public void ConfigureThreadPool()
    {
        ThreadPool.GetMinThreads(out int workerThreads, out int completionPortThreads);
        ThreadPool.SetMinThreads(Math.Max(workerThreads, ProducerCount + 2), completionPortThreads);
    }

    /// <summary>
    /// 构造只入队不消费的旧版积压队列，用于测量整型发布标记的实际保留内存。
    /// </summary>
    /// <returns>保留全部积压元素的旧版队列。</returns>
    [Benchmark(Baseline = true, Description = "Legacy - Create backlog")]
    [BenchmarkCategory("Backlog")]
    public object LegacyCreateBacklog()
    {
        var queue = new LegacyUltraMpscQueue<int>();
        for (int i = 0; i < ItemCount; i++)
            queue.Enqueue(i);
        return queue;
    }

    /// <summary>
    /// 构造只入队不消费的当前版积压队列，用于测量字节发布标记的实际保留内存。
    /// </summary>
    /// <returns>保留全部积压元素的当前版队列。</returns>
    [Benchmark(Description = "Current - Create backlog")]
    [BenchmarkCategory("Backlog")]
    public object CurrentCreateBacklog()
    {
        var queue = new global::TUtility.UltraMpscQueue<int>();
        for (int i = 0; i < ItemCount; i++)
            queue.Enqueue(i);
        return queue;
    }

    /// <summary>
    /// 在单线程中完成旧版队列的一次全量入队与全量出队。
    /// </summary>
    /// <returns>所有出队元素的校验和。</returns>
    [Benchmark(Baseline = true, Description = "Legacy - Single-thread round trip")]
    [BenchmarkCategory("RoundTrip")]
    public long LegacyRoundTrip()
    {
        var queue = new LegacyUltraMpscQueue<int>();
        for (int i = 0; i < ItemCount; i++)
            queue.Enqueue(i);

        long checksum = 0;
        for (int i = 0; i < ItemCount; i++)
        {
            if (!queue.TryDequeue(out int item))
                throw new InvalidOperationException("旧版队列未能返回全部预先入队的元素。");
            checksum += item;
        }

        return checksum;
    }

    /// <summary>
    /// 在单线程中完成当前版队列的一次全量入队与全量出队。
    /// </summary>
    /// <returns>所有出队元素的校验和。</returns>
    [Benchmark(Description = "Current - Single-thread round trip")]
    [BenchmarkCategory("RoundTrip")]
    public long CurrentRoundTrip()
    {
        var queue = new global::TUtility.UltraMpscQueue<int>();
        for (int i = 0; i < ItemCount; i++)
            queue.Enqueue(i);

        long checksum = 0;
        for (int i = 0; i < ItemCount; i++)
        {
            if (!queue.TryDequeue(out int item))
                throw new InvalidOperationException("当前版队列未能返回全部预先入队的元素。");
            checksum += item;
        }

        return checksum;
    }

    /// <summary>
    /// 让旧版队列在单次测量内反复创建并释放分段，以体现逐段分配成本。
    /// </summary>
    /// <returns>所有出队元素的校验和。</returns>
    [Benchmark(Baseline = true, Description = "Legacy - Segment reuse")]
    [BenchmarkCategory("SegmentReuse")]
    public long LegacySegmentReuse()
    {
        var queue = new LegacyUltraMpscQueue<int>();
        int itemsPerWave = ItemCount / WaveCount;
        long checksum = 0;

        for (int wave = 0; wave < WaveCount; wave++)
        {
            int firstValue = wave * itemsPerWave;
            for (int i = 0; i < itemsPerWave; i++)
                queue.Enqueue(firstValue + i);

            for (int i = 0; i < itemsPerWave; i++)
            {
                if (!queue.TryDequeue(out int item))
                    throw new InvalidOperationException("旧版队列在分段复用场景中丢失了元素。");
                checksum += item;
            }
        }

        return checksum;
    }

    /// <summary>
    /// 让当前版队列在单次测量内反复创建分段并复用底层数组，以衡量热路径与分配成本。
    /// </summary>
    /// <returns>所有出队元素的校验和。</returns>
    [Benchmark(Description = "Current - Segment reuse")]
    [BenchmarkCategory("SegmentReuse")]
    public long CurrentSegmentReuse()
    {
        var queue = new global::TUtility.UltraMpscQueue<int>();
        int itemsPerWave = ItemCount / WaveCount;
        long checksum = 0;

        for (int wave = 0; wave < WaveCount; wave++)
        {
            int firstValue = wave * itemsPerWave;
            for (int i = 0; i < itemsPerWave; i++)
                queue.Enqueue(firstValue + i);

            for (int i = 0; i < itemsPerWave; i++)
            {
                if (!queue.TryDequeue(out int item))
                    throw new InvalidOperationException("当前版队列在分段复用场景中丢失了元素。");
                checksum += item;
            }
        }

        return checksum;
    }

    /// <summary>
    /// 使用多个任务并发写入旧版队列，生产者结束后由基准线程统一出队。
    /// </summary>
    /// <returns>所有出队元素的校验和。</returns>
    [Benchmark(Baseline = true, Description = "Legacy - 8 producers")]
    [BenchmarkCategory("Mpsc")]
    public long LegacyMpscRoundTrip()
    {
        var queue = new LegacyUltraMpscQueue<int>();
        using var startSignal = new ManualResetEventSlim(false);
        var producerTasks = new Task[ProducerCount];

        for (int producerIndex = 0; producerIndex < ProducerCount; producerIndex++)
        {
            var producer = new LegacyProducer(queue, startSignal, producerIndex, ProducerCount, ItemCount);
            producerTasks[producerIndex] = Task.Run(producer.Run);
        }

        startSignal.Set();
        Task.WaitAll(producerTasks);
        return DrainLegacyQueue(queue);
    }

    /// <summary>
    /// 使用多个任务并发写入当前版队列，生产者结束后由基准线程统一出队。
    /// </summary>
    /// <returns>所有出队元素的校验和。</returns>
    [Benchmark(Description = "Current - 8 producers")]
    [BenchmarkCategory("Mpsc")]
    public long CurrentMpscRoundTrip()
    {
        var queue = new global::TUtility.UltraMpscQueue<int>();
        using var startSignal = new ManualResetEventSlim(false);
        var producerTasks = new Task[ProducerCount];

        for (int producerIndex = 0; producerIndex < ProducerCount; producerIndex++)
        {
            var producer = new CurrentProducer(queue, startSignal, producerIndex, ProducerCount, ItemCount);
            producerTasks[producerIndex] = Task.Run(producer.Run);
        }

        startSignal.Set();
        Task.WaitAll(producerTasks);
        return DrainCurrentQueue(queue);
    }

    /// <summary>
    /// 持续消费旧版队列，直到收到本次多生产者场景的全部元素。
    /// </summary>
    /// <param name="queue">旧版基准队列。</param>
    /// <returns>所有出队元素的校验和。</returns>
    long DrainLegacyQueue(LegacyUltraMpscQueue<int> queue)
    {
        int consumed = 0;
        long checksum = 0;
        while (consumed < ItemCount)
        {
            if (queue.TryDequeue(out int item))
            {
                checksum += item;
                consumed++;
            }
            else
            {
                Thread.SpinWait(4);
            }
        }

        return checksum;
    }

    /// <summary>
    /// 持续消费当前版队列，直到收到本次多生产者场景的全部元素。
    /// </summary>
    /// <param name="queue">当前生产版本队列。</param>
    /// <returns>所有出队元素的校验和。</returns>
    long DrainCurrentQueue(global::TUtility.UltraMpscQueue<int> queue)
    {
        int consumed = 0;
        long checksum = 0;
        while (consumed < ItemCount)
        {
            if (queue.TryDequeue(out int item))
            {
                checksum += item;
                consumed++;
            }
            else
            {
                Thread.SpinWait(4);
            }
        }

        return checksum;
    }

    /// <summary>
    /// 封装旧版队列生产任务的固定输入，避免两个版本采用不同的调度路径。
    /// </summary>
    sealed class LegacyProducer
    {
        /// <summary>接收本生产者写入元素的旧版队列。</summary>
        readonly LegacyUltraMpscQueue<int> _queue;

        /// <summary>保证全部生产者在消费者就绪后同时开始。</summary>
        readonly ManualResetEventSlim _startSignal;

        /// <summary>决定本生产者写入序列起点的编号。</summary>
        readonly int _producerIndex;

        /// <summary>决定本生产者写入序列步长的生产者总数。</summary>
        readonly int _producerCount;

        /// <summary>限定所有生产者合计写入的元素总数。</summary>
        readonly int _itemCount;

        /// <summary>
        /// 保存旧版生产任务运行所需的全部不可变输入。
        /// </summary>
        public LegacyProducer(LegacyUltraMpscQueue<int> queue, ManualResetEventSlim startSignal, int producerIndex, int producerCount, int itemCount)
        {
            _queue = queue;
            _startSignal = startSignal;
            _producerIndex = producerIndex;
            _producerCount = producerCount;
            _itemCount = itemCount;
        }

        /// <summary>
        /// 按生产者编号划分无重复整数序列并写入旧版队列。
        /// </summary>
        public void Run()
        {
            _startSignal.Wait();
            for (int value = _producerIndex; value < _itemCount; value += _producerCount)
                _queue.Enqueue(value);
        }
    }

    /// <summary>
    /// 封装当前版队列生产任务的固定输入，与旧版保持相同调度方式。
    /// </summary>
    sealed class CurrentProducer
    {
        /// <summary>接收本生产者写入元素的当前版队列。</summary>
        readonly global::TUtility.UltraMpscQueue<int> _queue;

        /// <summary>保证全部生产者在消费者就绪后同时开始。</summary>
        readonly ManualResetEventSlim _startSignal;

        /// <summary>决定本生产者写入序列起点的编号。</summary>
        readonly int _producerIndex;

        /// <summary>决定本生产者写入序列步长的生产者总数。</summary>
        readonly int _producerCount;

        /// <summary>限定所有生产者合计写入的元素总数。</summary>
        readonly int _itemCount;

        /// <summary>
        /// 保存当前版生产任务运行所需的全部不可变输入。
        /// </summary>
        public CurrentProducer(global::TUtility.UltraMpscQueue<int> queue, ManualResetEventSlim startSignal, int producerIndex, int producerCount, int itemCount)
        {
            _queue = queue;
            _startSignal = startSignal;
            _producerIndex = producerIndex;
            _producerCount = producerCount;
            _itemCount = itemCount;
        }

        /// <summary>
        /// 按生产者编号划分无重复整数序列并写入当前版队列。
        /// </summary>
        public void Run()
        {
            _startSignal.Wait();
            for (int value = _producerIndex; value < _itemCount; value += _producerCount)
                _queue.Enqueue(value);
        }
    }
}
