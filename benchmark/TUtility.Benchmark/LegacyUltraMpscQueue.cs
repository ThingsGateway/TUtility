namespace TUtility.Benchmark;

using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

/// <summary>
/// 冻结优化前实现，保留整型发布标记、全局计数器、消费者 CAS 与逐段分配行为作为基线。
/// </summary>
/// <typeparam name="T">队列元素类型。</typeparam>
internal sealed class LegacyUltraMpscQueue<T>
{
    /// <summary>每个分段可容纳的元素数量。</summary>
    const int SegmentSize = 256;

    /// <summary>
    /// 保存基线版本的数据数组、整型发布标记和读写索引。
    /// </summary>
    sealed class Segment
    {
        /// <summary>保存生产者写入且等待消费者读取的元素。</summary>
        public readonly T[] Buffer;

        /// <summary>以整型零和一标识对应槽位是否已经完成发布。</summary>
        public readonly int[] Sequence;

        /// <summary>记录生产者已经预留到的槽位位置。</summary>
        public int WriteIndex;

        /// <summary>记录单消费者下一次读取的槽位位置。</summary>
        public int ReadIndex;

        /// <summary>连接容量耗尽后创建的下一个分段。</summary>
        public Segment? Next;

        /// <summary>
        /// 从共享数组池租用基线版本所需的数据区与整型发布标记区。
        /// </summary>
        public Segment()
        {
            Buffer = ArrayPool<T>.Shared.Rent(SegmentSize);
            Sequence = ArrayPool<int>.Shared.Rent(SegmentSize);
            for (int i = 0; i < SegmentSize; i++)
                Sequence[i] = 0;
        }

        /// <summary>
        /// 消费完成后将两个底层数组归还共享数组池。
        /// </summary>
        public void Return()
        {
            ArrayPool<T>.Shared.Return(Buffer, RuntimeHelpers.IsReferenceOrContainsReferences<T>());
            ArrayPool<int>.Shared.Return(Sequence);
        }
    }

    /// <summary>
    /// 隔离队头、队尾和统计字段，保持基线版本原有的缓存行布局。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    struct Padding { }

#pragma warning disable CA1823
#pragma warning disable CS0169
    /// <summary>隔离对象起始位置与队头引用。</summary>
    Padding _pad0;

    /// <summary>指向单消费者当前读取的分段。</summary>
    volatile Segment _head;

    /// <summary>隔离队头引用与队尾引用。</summary>
    Padding _pad1;

    /// <summary>指向多个生产者当前写入的分段。</summary>
    volatile Segment _tail;

    /// <summary>隔离队尾引用与全局统计计数器。</summary>
    Padding _pad2;
#pragma warning restore CA1823
#pragma warning restore CS0169

    /// <summary>记录基线版本累计完成的入队调用数。</summary>
    long _enqueueCount;

    /// <summary>记录基线版本累计完成的出队元素数。</summary>
    long _dequeueCount;

    /// <summary>
    /// 创建基线队列及其首个分段。
    /// </summary>
    public LegacyUltraMpscQueue()
    {
        var segment = new Segment();
        _head = _tail = segment;
    }

    /// <summary>
    /// 使用优化前的全局计数与分段扩展逻辑将元素加入队列。
    /// </summary>
    /// <param name="item">需要发布的元素。</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Enqueue(T item)
    {
        Interlocked.Increment(ref _enqueueCount);

        while (true)
        {
            var tail = _tail;
            int index = Interlocked.Increment(ref tail.WriteIndex) - 1;

            if (index < SegmentSize)
            {
                tail.Buffer[index] = item;
                Volatile.Write(ref tail.Sequence[index], 1);
                return;
            }

            if (index == SegmentSize)
            {
                var newSegment = new Segment();
                if (Interlocked.CompareExchange(ref tail.Next, newSegment, null) == null)
                    Interlocked.CompareExchange(ref _tail, newSegment, tail);
            }
            else
            {
                SpinWait spinWait = default;
                while (Volatile.Read(ref tail.Next) == null)
                    spinWait.SpinOnce();

                Interlocked.CompareExchange(ref _tail, tail.Next, tail);
            }
        }
    }

    /// <summary>
    /// 使用优化前的消费者 CAS 与全局出队计数尝试读取一个元素。
    /// </summary>
    /// <param name="item">成功时接收队首元素。</param>
    /// <returns>存在已发布元素时返回 true，否则返回 false。</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryDequeue(out T item)
    {
        var head = _head;

        while (true)
        {
            int read = head.ReadIndex;
            int write = Volatile.Read(ref head.WriteIndex);

            if (read >= write || read >= SegmentSize)
            {
                var next = Volatile.Read(ref head.Next);
                if (next == null)
                {
                    item = default!;
                    return false;
                }

                if (read >= SegmentSize || (read >= write && write <= SegmentSize))
                {
                    _head = next;
                    head.Return();
                    head = next;
                    continue;
                }
            }

            if (Volatile.Read(ref head.Sequence[read]) == 0)
            {
                item = default!;
                return false;
            }

            if (Interlocked.CompareExchange(ref head.ReadIndex, read + 1, read) == read)
            {
                item = head.Buffer[read];
                head.Buffer[read] = default!;
                Volatile.Write(ref head.Sequence[read], 0);
                Interlocked.Increment(ref _dequeueCount);
                return true;
            }
        }
    }
}
