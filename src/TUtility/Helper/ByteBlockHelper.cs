//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using System.Runtime.CompilerServices;
using System.Text;

using TouchSocket.Core;

namespace TUtility;


/// <summary>
/// 提供字节块扩展方法的静态类。
/// </summary>
public static class ByteBlockHelper
{

    #region ToArray

    /// <summary>
    /// 将指定的字节块转换为【新】字节数组。
    /// </summary>
    /// <typeparam name="TByteBlock">实现<see cref="IByteBlock"/>接口的字节块类型。</typeparam>
    /// <param name="byteBlock">字节块对象。</param>
    /// <param name="offset">起始偏移量。</param>
    /// <param name="length">要转换为数组的长度。</param>
    /// <returns>包含指定长度的【新】字节数组。</returns>
    public static byte[] ToArray<TByteBlock>(this TByteBlock byteBlock, int offset, int length) where TByteBlock : IByteBlockCore
    {
        return byteBlock.Span.Slice(offset, length).ToArray();
    }

    /// <summary>
    /// 将指定的字节块转换为【新】字节数组，从指定偏移量开始，直到字节块的末尾。
    /// </summary>
    /// <typeparam name="TByteBlock">实现<see cref="IByteBlock"/>接口的字节块类型。</typeparam>
    /// <param name="byteBlock">字节块对象。</param>
    /// <param name="offset">起始偏移量。</param>
    /// <returns>从指定偏移量到字节块末尾的【新】字节数组。</returns>
    public static byte[] ToArray<TByteBlock>(this TByteBlock byteBlock, int offset) where TByteBlock : IByteBlockCore
    {
        return ToArray(byteBlock, offset, byteBlock.Length - offset);
    }


    /// <summary>
    /// 将指定的字节块从当前位置<see cref="IByteBlockCore.Position"/>转换为【新】字节数组，直到字节块的末尾。
    /// </summary>
    /// <typeparam name="TByteBlock">实现<see cref="IByteBlock"/>接口的字节块类型。</typeparam>
    /// <param name="byteBlock">字节块对象。</param>
    /// <returns>从当前位置到字节块末尾的【新】字节数组。</returns>
    public static byte[] ToArrayTake<TByteBlock>(this TByteBlock byteBlock) where TByteBlock : IByteBlockReader
    {
        return ToArray(byteBlock, byteBlock.Position, byteBlock.CanReadLength);
    }

    /// <summary>
    /// 将指定的字节块从当前位置<see cref="IByteBlockCore.Position"/>转换为【新】字节数组，指定长度。
    /// </summary>
    /// <typeparam name="TByteBlock">实现<see cref="IByteBlock"/>接口的字节块类型。</typeparam>
    /// <param name="byteBlock">字节块对象。</param>
    /// <param name="length">要转换为数组的长度。</param>
    /// <returns>从当前位置开始，指定长度的【新】字节数组。</returns>
    public static byte[] ToArrayTake<TByteBlock>(this TByteBlock byteBlock, int length) where TByteBlock : IByteBlockReader
    {
        return ToArray(byteBlock, byteBlock.Position, length);
    }

    #endregion ToArray

    #region AsSegment

    /// <summary>
    /// 将字节块【作为】数组段。
    /// <para>
    /// 【作为】的意思是，导出的数据内存实际上依旧是<see cref="IByteBlockReader"/>生命周期内的，不能脱离生命周期使用。
    /// </para>
    /// </summary>
    /// <typeparam name="TByteBlock">实现<see cref="IByteBlockReader"/>接口的字节块类型。</typeparam>
    /// <param name="byteBlock">要转换的字节块实例。</param>
    /// <param name="offset">数组段的起始偏移量。</param>
    /// <param name="length">数组段的长度。</param>
    /// <returns>一个包含指定偏移量和长度的数组段。</returns>
    public static ArraySegment<byte> AsSegment<TByteBlock>(this TByteBlock byteBlock, int offset, int length) where TByteBlock : IByteBlockReader
    {
        return byteBlock.Memory.Slice(offset, length).GetArray();
    }

    /// <summary>
    /// 将字节块【作为】数组段，从指定偏移量开始，长度为可读长度。
    /// <para>
    /// 【作为】的意思是，导出的数据内存实际上依旧是<see cref="IByteBlockReader"/>生命周期内的，不能脱离生命周期使用。
    /// </para>
    /// </summary>
    /// <typeparam name="TByteBlock">实现<see cref="IByteBlockReader"/>接口的字节块类型。</typeparam>
    /// <param name="byteBlock">要转换的字节块实例。</param>
    /// <param name="offset">数组段的起始偏移量。</param>
    /// <returns>一个从指定偏移量开始，长度为可读长度的数组段。</returns>
    public static ArraySegment<byte> AsSegment<TByteBlock>(this TByteBlock byteBlock, int offset) where TByteBlock : IByteBlockReader
    {
        return AsSegment(byteBlock, offset, byteBlock.Length - offset);
    }

    /// <summary>
    /// 将字节块【作为】数组段，从头开始，长度为指定长度。
    /// <para>
    /// 【作为】的意思是，导出的数据内存实际上依旧是<see cref="IByteBlockReader"/>生命周期内的，不能脱离生命周期使用。
    /// </para>
    /// </summary>
    /// <typeparam name="TByteBlock">实现<see cref="IByteBlockReader"/>接口的字节块类型。</typeparam>
    /// <param name="byteBlock">要转换的字节块实例。</param>
    /// <returns>一个从头开始，长度为字节块长度的数组段。</returns>
    public static ArraySegment<byte> AsSegment<TByteBlock>(this TByteBlock byteBlock) where TByteBlock : IByteBlockReader
    {
        return AsSegment(byteBlock, 0, byteBlock.Length);
    }

    /// <summary>
    /// 将字节块【作为】数组段，从当前位置开始，指定长度。
    /// <para>
    /// 【作为】的意思是，导出的数据内存实际上依旧是<see cref="IByteBlockReader"/>生命周期内的，不能脱离生命周期使用。
    /// </para>
    /// </summary>
    /// <typeparam name="TByteBlock">实现<see cref="IByteBlockReader"/>接口的字节块类型。</typeparam>
    /// <param name="byteBlock">要转换的字节块实例。</param>
    /// <param name="length">数组段的长度。</param>
    /// <returns>一个从当前位置开始，指定长度的数组段。</returns>
    public static ArraySegment<byte> AsSegmentTake<TByteBlock>(this TByteBlock byteBlock, int length) where TByteBlock : IByteBlockReader
    {
        return AsSegment(byteBlock, byteBlock.Position, length);
    }

    /// <summary>
    /// 将字节块【作为】数组段，从当前位置开始，长度为可读长度。
    /// <para>
    /// 【作为】的意思是，导出的数据内存实际上依旧是<see cref="IByteBlockReader"/>生命周期内的，不能脱离生命周期使用。
    /// </para>
    /// </summary>
    /// <typeparam name="TByteBlock">实现<see cref="IByteBlockReader"/>接口的字节块类型。</typeparam>
    /// <param name="byteBlock">要转换的字节块实例。</param>
    /// <returns>一个从当前位置开始，长度为可读长度的数组段。</returns>
    public static ArraySegment<byte> AsSegmentTake<TByteBlock>(this TByteBlock byteBlock) where TByteBlock : IByteBlockReader
    {
        return AsSegment(byteBlock, byteBlock.Position, byteBlock.CanReadLength);
    }
    /// <inheritdoc/>
    public static string ToString<TByteBlock>(this TByteBlock byteBlock, int offset, int length) where TByteBlock : IByteBlockReader
    {
        return byteBlock.Span.Slice(offset, length).ToString(Encoding.UTF8);
    }

    /// <inheritdoc/>
    public static string ToString<TByteBlock>(this TByteBlock byteBlock, int offset) where TByteBlock : IByteBlockReader
    {
        return byteBlock.Span.Slice(offset, byteBlock.Length - offset).ToString(Encoding.UTF8);

    }
    #endregion AsSegment

    #region ToString


    /// <summary>
    /// 将字节块转换为字符串。
    /// </summary>
    /// <typeparam name="TByteBlock">字节块类型。</typeparam>
    /// <param name="byteBlock">字节块。</param>
    /// <param name="offset">偏移量。</param>
    /// <param name="length">长度。</param>
    /// <returns>字符串。</returns>
    public static string ToString<TByteBlock>(this TByteBlock byteBlock, long offset, long length) where TByteBlock : IBytesReader
    {
        return byteBlock.TotalSequence.Slice(offset, length).ToString(Encoding.UTF8);
    }


    /// <inheritdoc/>
    public static string ToString<TByteBlock>(this TByteBlock byteBlock, long offset) where TByteBlock : IBytesReader
    {
        return ToString(byteBlock, offset, byteBlock.BytesRead + byteBlock.BytesRemaining - offset);

    }
    /// <inheritdoc/>
    public static string ToString<TByteBlock>(this TByteBlock byteBlock) where TByteBlock : IBytesReader
    {
        return byteBlock.TotalSequence.ToString(Encoding.UTF8);
    }
    #endregion ToString

    #region ToHexString


    /// <summary>
    /// 将字节块转换为十六进制字符串。
    /// </summary>
    /// <typeparam name="TByteBlock">字节块类型。</typeparam>
    /// <param name="byteBlock">字节块。</param>
    /// <param name="offset">偏移量。</param>
    /// <param name="length">长度。</param>
    /// <param name="splite">分隔符。</param>
    /// <returns>十六进制字符串。</returns>
    public static string ToHexString<TByteBlock>(this TByteBlock byteBlock, long offset, long length, char splite = default) where TByteBlock : IBytesReader
    {
        return byteBlock.TotalSequence.Slice(offset, length).ToHexString(splite);
    }
    /// <summary>
    /// 将只读字节序列转换为十六进制字符串。
    /// </summary>
    /// <param name="byteBlock">字节序列。</param>
    /// <param name="splite">分隔符。</param>
    /// <returns>十六进制字符串。</returns>
    public static string ToHexString(this ReadOnlySequence<byte> byteBlock, char splite = default)
    {
        return ArrayHelper.ToHexString(byteBlock, splite);
    }

    /// <inheritdoc/>
    public static string ToHexString<TByteBlock>(this TByteBlock byteBlock, long offset, char splite = default) where TByteBlock : IBytesReader
    {
        return ToHexString(byteBlock, offset, byteBlock.BytesRead + byteBlock.BytesRemaining - offset, splite);

    }
    /// <inheritdoc/>
    public static string ToHexString<TByteBlock>(this TByteBlock byteBlock, char splite = default) where TByteBlock : IBytesReader
    {
        return byteBlock.TotalSequence.ToHexString(splite);

    }

    #endregion ToHexString


    /// <summary>
    /// 在 <see cref="ReadOnlySequence{T}"/> 中查找第一个与指定 <see cref="byte"/> 匹配的子序列的起始索引。
    /// <para>如果未找到则返回 -1。</para>
    /// </summary>
    /// <param name="sequence">要搜索的字节序列。</param>
    /// <param name="firstByte">要查找的字节。</param>
    /// <returns>匹配子序列的起始索引，未找到则返回 -1。</returns>
    public static long IndexOf(this ReadOnlySequence<byte> sequence, byte firstByte)
    {

        if (sequence.Length < 1)
        {
            return -1;
        }

        long globalPosition = 0;
        var enumerator = sequence.GetEnumerator();

        // 遍历每个内存段
        while (enumerator.MoveNext())
        {
            var currentSpan = enumerator.Current.Span;
            var localIndex = 0;

            // 在当前段中搜索首字节
            while (localIndex < currentSpan.Length)
            {
                // 查找首字节匹配位置
                var matchIndex = currentSpan.Slice(localIndex).IndexOf(firstByte);
                if (matchIndex == -1)
                {
                    break;
                }

                localIndex += matchIndex;
                var globalIndex = globalPosition + localIndex;

                // 检查剩余长度是否足够
                if (sequence.Length - globalIndex < 1)
                {
                    return -1;
                }

                // 检查完整匹配
                if (IsMatch(sequence, globalIndex, firstByte))
                {
                    return globalIndex;
                }

                localIndex++; // 继续搜索下一个位置
            }
            globalPosition += currentSpan.Length;
        }
        return -1;
    }

    private static bool IsMatch(ReadOnlySequence<byte> sequence, long start, byte value)
    {
        return sequence.Slice(start, 1).First.Span[0] == value;
    }


    /// <summary>
    /// 获取指定索引位置的字节。
    /// </summary>
    /// <param name="sequence">字节序列。</param>
    /// <param name="index">索引。</param>
    /// <returns>字节值。</returns>
    public static byte GetByte(this ReadOnlySequence<byte> sequence, long index)
    {
        return sequence.Slice(index).First.Span[0];
    }

    /// <summary>
    /// 计算指定区间字节的和
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"></exception>
    public static long SumRange(this ReadOnlySequence<byte> sequence, long start, long count)
    {
        if (start < 0 || count < 0 || start + count > sequence.Length)
            throw new ArgumentOutOfRangeException();

        long sum = 0;
        long remaining = count;

        foreach (var segment in sequence)
        {
            if (start >= segment.Length)
            {
                // 起点不在当前段
                start -= segment.Length;
                continue;
            }

            var span = segment.Span;
            int take = (int)Math.Min(segment.Length - start, remaining);

            for (int i = 0; i < take; i++)
                sum += span[(int)start + i];

            remaining -= take;
            start = 0; // 后续段从头开始

            if (remaining == 0)
                break;
        }

        return sum;
    }

    /// <summary>
    /// 比较 ReadOnlySequence 与 ReadOnlySpan 的内容是否一致。
    /// </summary>
    public static bool SequenceEqual<T>(this ReadOnlySequence<T> sequence, ReadOnlySpan<T> other)
        where T : IEquatable<T>
    {
        if (sequence.Length != other.Length)
            return false;

        // 单段，直接比较
        if (sequence.IsSingleSegment)
        {
            return sequence.First.Span.SequenceEqual(other);
        }

        // 多段，逐段比较
        int offset = 0;
        foreach (var segment in sequence)
        {
            var span = segment.Span;
            if (!other.Slice(offset, span.Length).SequenceEqual(span))
                return false;
            offset += span.Length;
        }

        return true;
    }


    /// <summary>
    /// 将指定的字节块从当前位置<see cref="IByteBlockCore.Position"/>转换为【新】字节数组，指定长度。
    /// </summary>
    /// <typeparam name="TByteBlock">实现<see cref="IByteBlock"/>接口的字节块类型。</typeparam>
    /// <param name="byteBlock">字节块对象。</param>
    /// <param name="length">要转换为数组的长度。</param>
    /// <returns>从当前位置开始，指定长度的【新】字节数组。</returns>
    public static byte[] ToArrayTake<TByteBlock>(this TByteBlock byteBlock, long length) where TByteBlock : IBytesReader
    {
        return byteBlock.TotalSequence.Slice(byteBlock.BytesRead, length).ToArray();
    }

    /// <summary>
    /// 将只读字节序列转换为字节数组（使用数组池）。
    /// </summary>
    /// <param name="byteBlock">字节序列。</param>
    /// <returns>字节数组。</returns>
    public static byte[] ToArrayPool(in this ReadOnlySequence<byte> byteBlock)
    {
        var length = (int)byteBlock.Length;
        var bytes = arrayPool.Rent(length);
        byteBlock.Slice(0, length).CopyTo(bytes);
        return bytes.AsMemory().Slice(0, (int)length).ToArray();
    }
    private static ArrayPool<byte> arrayPool = ArrayPool<byte>.Shared;

    /// <summary>
    /// 将字节块转换为字节数组（使用数组池）。
    /// </summary>
    /// <typeparam name="TByteBlock">字节块类型。</typeparam>
    /// <param name="byteBlock">字节块。</param>
    /// <param name="length">长度。</param>
    /// <returns>字节数组。</returns>
    public static Memory<byte> ToArrayTakePool<TByteBlock>(this TByteBlock byteBlock, long length) where TByteBlock : IBytesReader
    {
        var len = (int)length;
        var bytes = arrayPool.Rent(len);
        byteBlock.Sequence.Slice(0, length).CopyTo(bytes);
        return bytes.AsMemory().Slice(0, len);
    }
    /// <summary>
    /// 将字节块写入字节序列。
    /// </summary>
    /// <typeparam name="TByteBlock">字节块类型。</typeparam>
    /// <param name="byteBlock">字节块。</param>
    /// <param name="bytes">字节序列。</param>
    public static void Write<TByteBlock>(ref TByteBlock byteBlock, ReadOnlySequence<byte> bytes) where TByteBlock : IBytesWriter
    {
        foreach (var item in bytes)
        {
            byteBlock.Write(item.Span);
        }
    }

    /// <summary>
    /// 写入只读字节序列。
    /// </summary>
    /// <param name="byteBlock">字节块。</param>
    /// <param name="bytes">字节序列。</param>
    public static void Write(ByteBlock byteBlock, ReadOnlySequence<byte> bytes)
    {
        foreach (var item in bytes)
        {
            byteBlock.Write(item.Span);
        }
    }

    /// <summary>
    /// 回写值（int位置）。
    /// </summary>
    /// <typeparam name="TWriter">写入器类型。</typeparam>
    /// <typeparam name="T">值类型。</typeparam>
    /// <param name="writer">写入器。</param>
    /// <param name="value">值。</param>
    /// <param name="endianType">端序。</param>
    /// <param name="pos">位置。</param>
    public static void WriteBackValue<TWriter, T>(ref TWriter writer, T value, EndianType endianType, int pos)
    where T : unmanaged
    where TWriter : IByteBlockWriter
    {
        var nowPos = (int)writer.WrittenCount - pos;
        writer.Advance(-nowPos);
        var size = Unsafe.SizeOf<T>();
        var span = writer.GetSpan(size);
        TouchSocketBitConverter.GetBitConverter(endianType).WriteBytes(span, value);
        writer.Advance(nowPos);

    }

    /// <summary>
    /// 回写值（long位置）。
    /// </summary>
    /// <typeparam name="TWriter">写入器类型。</typeparam>
    /// <typeparam name="T">值类型。</typeparam>
    /// <param name="writer">写入器。</param>
    /// <param name="value">值。</param>
    /// <param name="endianType">端序。</param>
    /// <param name="pos">位置。</param>
    public static void WriteBackValue<TWriter, T>(ref TWriter writer, T value, EndianType endianType, long pos)
where T : unmanaged
where TWriter : IByteBlockWriter
    {
        var nowPos = (int)(writer.WrittenCount - pos);
        writer.Advance(-nowPos);
        var size = Unsafe.SizeOf<T>();
        var span = writer.GetSpan(size);
        TouchSocketBitConverter.GetBitConverter(endianType).WriteBytes(span, value);
        writer.Advance(nowPos);

    }

    /// <summary>
    /// 读取普通字符串。
    /// </summary>
    /// <typeparam name="TReader">读取器类型。</typeparam>
    /// <param name="reader">读取器。</param>
    /// <param name="length">长度。</param>
    /// <returns>字符串。</returns>
    public static string ReadNormalString<TReader>(ref TReader reader, int length)
    where TReader : IBytesReader
    {
        var span = reader.GetSpan(length).Slice(0, length);
        var str = span.ToString(Encoding.UTF8);
        reader.Advance(length);
        return str;
    }

    /// <summary>
    /// 回写普通字符串。
    /// </summary>
    /// <typeparam name="TWriter">写入器类型。</typeparam>
    /// <param name="writer">写入器。</param>
    /// <param name="value">字符串值。</param>
    /// <param name="encoding">编码。</param>
    /// <param name="pos">位置。</param>
    public static void WriteBackNormalString<TWriter>(ref TWriter writer, string value, Encoding encoding, int pos)
where TWriter : IByteBlockWriter
    {
        var nowPos = (int)(writer.WrittenCount - pos);
        writer.Advance(-nowPos);
        WriterExtension.WriteNormalString(ref writer, value, encoding);
        writer.Advance(nowPos);

    }


    /// <summary>
    /// 写入普通字符串到跨度。
    /// </summary>
    /// <param name="span">字节跨度。</param>
    /// <param name="value">字符串值。</param>
    /// <param name="encoding">编码。</param>
    /// <returns>写入的字节数。</returns>
    public static int WriteNormalString(this Span<byte> span, string value, Encoding? encoding = null)
    {
        encoding ??= Encoding.UTF8;
        var maxSize = encoding.GetMaxByteCount(value.Length);
        var chars = value.AsSpan();

        unsafe
        {
            fixed (char* p = &chars[0])
            {
                fixed (byte* p1 = &span[0])
                {
                    var len = encoding.GetBytes(p, chars.Length, p1, maxSize);
                    return len;
                }
            }
        }

    }
}