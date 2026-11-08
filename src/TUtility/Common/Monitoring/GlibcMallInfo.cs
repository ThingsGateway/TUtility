using System.Runtime.InteropServices;

namespace TUtility;

/// <summary>与 glibc 的十个 size_t 字段保持顺序和指针宽度一致，支持三十二及六十四位进程。</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GlibcMallInfo
{
    /// <summary>非独立映射的 arena 空间。</summary>
    internal nuint Arena;
    /// <summary>普通空闲块数量。</summary>
    internal nuint OrdinaryFreeBlocks;
    /// <summary>快速空闲块数量。</summary>
    internal nuint FastFreeBlocks;
    /// <summary>独立映射区域数量。</summary>
    internal nuint MappedRegions;
    /// <summary>独立映射区域总字节。</summary>
    internal nuint MappedBytes;
    /// <summary>接口保留的历史最高用量字段。</summary>
    internal nuint HistoricalMaximum;
    /// <summary>快速空闲块的字节量，已包含在总空闲量中。</summary>
    internal nuint FastFreeBytes;
    /// <summary>arena 中分配器登记在用的字节量。</summary>
    internal nuint InUseBytes;
    /// <summary>arena 中所有空闲块的字节量。</summary>
    internal nuint FreeBytes;
    /// <summary>主 arena 堆尾空闲块的字节量。</summary>
    internal nuint MainHeapTopFreeBytes;
}
