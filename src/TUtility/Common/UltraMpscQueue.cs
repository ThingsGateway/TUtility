//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

namespace TUtility;

using System;
using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

/// <summary>
/// 高性能多生产者单消费者队列。
/// </summary>
/// <typeparam name="T">元素类型。</typeparam>
public sealed class UltraMpscQueue<T>
{
    const int SegmentSize = 256;

    /// <summary>
    /// 保存固定容量的数据槽；对象外壳交由 GC 回收，底层数组继续使用共享数组池。
    /// </summary>
    sealed class Segment
    {
        public readonly T[] Buffer;

        /// <summary>以零和一标识槽位是否发布，并提供生产者到消费者的内存屏障。</summary>
        public readonly byte[] Sequence;
        public int WriteIndex;
        public int ReadIndex;
        public Segment? Next;

        /// <summary>
        /// 从共享数组池租用数据区和发布标记区。
        /// </summary>
        public Segment()
        {
            Buffer = ArrayPool<T>.Shared.Rent(SegmentSize);
            Sequence = ArrayPool<byte>.Shared.Rent(SegmentSize);
            Array.Clear(Sequence, 0, SegmentSize);
        }

        /// <summary>
        /// 消费完成后归还底层数组，分段对象本身不复用以避免 ABA 与生产者热路径同步。
        /// </summary>
        public void Return()
        {
            ArrayPool<T>.Shared.Return(Buffer, RuntimeHelpers.IsReferenceOrContainsReferences<T>());
            ArrayPool<byte>.Shared.Return(Sequence);
        }
    }

    [StructLayout(LayoutKind.Sequential, Size = 64)]
    struct Padding { }

#pragma warning disable CA1823
#pragma warning disable CS0169
    Padding _pad0;

    volatile Segment _head;

    Padding _pad1;

    volatile Segment _tail;

    Padding _pad2;
#pragma warning restore CA1823
#pragma warning restore CS0169

    /// <summary>
    /// 初始化 UltraMpscQueue 队列。
    /// </summary>
    public UltraMpscQueue()
    {
        var seg = new Segment();
        _head = _tail = seg;
    }

    /// <summary>
    /// 入队。
    /// </summary>
    /// <param name="item">元素。</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Enqueue(T item)
    {
        while (true)
        {
            var tail = _tail;
            int index = Interlocked.Increment(ref tail.WriteIndex) - 1;

            if (index < SegmentSize)
            {
                tail.Buffer[index] = item;
                Volatile.Write(ref tail.Sequence[index], (byte)1);
                return;
            }

            if (index == SegmentSize)
            {
                var newSeg = new Segment();

                if (Interlocked.CompareExchange(ref tail.Next, newSeg, null) == null)
                {
                    Interlocked.CompareExchange(ref _tail, newSeg, tail);
                }
                else
                {
                    newSeg.Return();
                }
            }
            else
            {
                SpinWait sw = default;
                while (Volatile.Read(ref tail.Next) == null)
                    sw.SpinOnce();

                Interlocked.CompareExchange(ref _tail, tail.Next, tail);
            }
        }
    }

    /// <summary>
    /// 尝试出队。
    /// </summary>
    /// <param name="item">元素。</param>
    /// <returns>如果成功，则为 true；否则为 false。</returns>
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

            head.ReadIndex = read + 1;
            item = head.Buffer[read];
            head.Buffer[read] = default!;
            Volatile.Write(ref head.Sequence[read], (byte)0);
            return true;
        }
    }

    /// <summary>
    /// 等待出队。
    /// </summary>
    /// <param name="item">元素。</param>
    /// <param name="spinCount">自旋次数。</param>
    /// <returns>如果成功，则为 true；否则为 false。</returns>
    public bool WaitDequeue(out T item, int spinCount = 32)
    {
        SpinWait sw = new();

        for (int i = 0; i < spinCount; i++)
        {
            if (TryDequeue(out item))
                return true;

            sw.SpinOnce();
        }

        Thread.Yield();

        return TryDequeue(out item);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static void Prefetch<TRef>(ref TRef location)
    {
        _ = location;
    }

    /// <summary>
    /// 批量出队到 Span。
    /// </summary>
    /// <param name="dst">目标 Span。</param>
    /// <returns>出队数量。</returns>
    public int DrainSpan(Span<T> dst)
    {
        int count = 0;
        var head = _head;

        while (count < dst.Length)
        {
            int read = head.ReadIndex;
            int write = Volatile.Read(ref head.WriteIndex);

            if (read >= SegmentSize)
            {
                var next = Volatile.Read(ref head.Next);
                if (next == null)
                    break;

                _head = next;
                head.Return();
                head = next;
                continue;
            }

            if (read >= write)
            {
                var next = Volatile.Read(ref head.Next);
                if (next == null)
                    break;

                _head = next;
                head.Return();
                head = next;
                continue;
            }

            int available = Math.Min(write - read, SegmentSize - read);
            int toCopy = Math.Min(available, dst.Length - count);

            Prefetch(ref head.Buffer[read]);

            int actualCopy = 0;
            for (int i = 0; i < toCopy; i++)
            {
                if (Volatile.Read(ref head.Sequence[read + i]) == 0)
                    break;

                dst[count + i] = head.Buffer[read + i];
                head.Buffer[read + i] = default!;
                Volatile.Write(ref head.Sequence[read + i], (byte)0);
                actualCopy++;
            }

            if (actualCopy == 0)
                break;

            head.ReadIndex += actualCopy;
            count += actualCopy;
        }

        return count;
    }

    /// <summary>
    /// 批量出队到数组。
    /// </summary>
    /// <param name="dst">目标数组。</param>
    /// <returns>出队数量。</returns>
    public int DrainArray(T[] dst)
    {
        int count = 0;
        var head = _head;

        while (count < dst.Length)
        {
            int read = head.ReadIndex;
            int write = Volatile.Read(ref head.WriteIndex);

            if (read >= SegmentSize)
            {
                var next = Volatile.Read(ref head.Next);
                if (next == null)
                    break;

                _head = next;
                head.Return();
                head = next;
                continue;
            }

            if (read >= write)
            {
                var next = Volatile.Read(ref head.Next);
                if (next == null)
                    break;

                _head = next;
                head.Return();
                head = next;
                continue;
            }

            int available = Math.Min(write - read, SegmentSize - read);
            int toCopy = Math.Min(available, dst.Length - count);

            Prefetch(ref head.Buffer[read]);

            int actualCopy = 0;
            for (int i = 0; i < toCopy; i++)
            {
                if (Volatile.Read(ref head.Sequence[read + i]) == 0)
                    break;

                dst[count + i] = head.Buffer[read + i];
                head.Buffer[read + i] = default!;
                Volatile.Write(ref head.Sequence[read + i], (byte)0);
                actualCopy++;
            }

            if (actualCopy == 0)
                break;

            head.ReadIndex += actualCopy;
            count += actualCopy;
        }

        return count;
    }

    /// <summary>
    /// 尝试查看队首元素。
    /// </summary>
    /// <param name="item">元素。</param>
    /// <returns>如果成功，则为 true；否则为 false。</returns>
    public bool TryPeek(out T item)
    {
        var head = _head;

        while (true)
        {
            int read = head.ReadIndex;
            int write = Volatile.Read(ref head.WriteIndex);

            if (read >= SegmentSize)
            {
                var next = Volatile.Read(ref head.Next);
                if (next == null)
                {
                    item = default!;
                    return false;
                }
                head = next;
                continue;
            }

            if (read >= write)
            {
                var next = Volatile.Read(ref head.Next);
                if (next == null)
                {
                    item = default!;
                    return false;
                }
                head = next;
                continue;
            }

            if (Volatile.Read(ref head.Sequence[read]) == 0)
            {
                item = default!;
                return false;
            }

            item = head.Buffer[read];
            return true;
        }
    }

    /// <summary>
    /// 获取遍历当前分段得到的队列元素估算数量。
    /// </summary>
    /// <remarks>并发入队或出队期间结果可能发生变化，但读取不会在生产者路径制造全局计数热点。</remarks>
    public long Count
    {
        get
        {
            long count = 0;
            var segment = _head;
            var tail = _tail;

            while (segment != null)
            {
                int read = Math.Min(Volatile.Read(ref segment.ReadIndex), SegmentSize);
                int write = Math.Min(Volatile.Read(ref segment.WriteIndex), SegmentSize);
                if (write > read)
                    count += write - read;

                if (ReferenceEquals(segment, tail))
                    break;

                segment = Volatile.Read(ref segment.Next);
            }

            return count;
        }
    }

    /// <summary>
    /// 获取队列是否为空。
    /// </summary>
    public bool IsEmpty
    {
        get
        {
            var head = _head;
            return Volatile.Read(ref head.ReadIndex) >= Volatile.Read(ref head.WriteIndex)
                && Volatile.Read(ref head.Next) == null;
        }
    }
}
