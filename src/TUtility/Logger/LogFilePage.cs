namespace TUtility.Log;

/// <summary>文件分页只持有当前页文本及继续读取的位置，不保留整个文件。</summary>
public sealed record LogFilePage(LogFileEntry[] Entries, long BeforeOffset, long FileLength);

/// <summary>保留原始字节位置供分页和选中详情使用；预览截断不改变磁盘中的完整日志。</summary>
public sealed record LogFileEntry(LogData Data, long Offset, long ByteLength, bool IsTruncated);
