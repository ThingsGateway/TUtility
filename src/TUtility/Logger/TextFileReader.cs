

using System.Text;
using System.Text.Json.Serialization;

using TouchSocket.Core;

using TUtility;

namespace TUtility.Log;

/// <summary>
/// 日志数据
/// </summary>
public class LogData
{
    /// <summary>
    /// 异常
    /// </summary>
    public string? ExceptionString { get; set; }

    /// <summary>
    /// 级别
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<LogLevel>))]
    public LogLevel LogLevel { get; set; }

    /// <summary>
    /// 时间
    /// </summary>
    public string? LogTime { get; set; }

    /// <summary>
    /// 消息
    /// </summary>
    public string? Message { get; set; }

    /// <summary>
    /// 来源
    /// </summary>
    public string? Source { get; set; }
}

/// <summary>日志文本文件倒序读取</summary>
sealed class LogDataCache
{
    public LogData[]? LogDatas { get; set; }
    public long Length { get; set; }
}

/// <summary>高性能日志文件读取器（支持倒序读取）</summary>
public static class TextFileReader
{
    private static readonly ExpiringDictionary<(string, TouchSocket.Core.LogLevel, int), LogDataCache> _cache = new(tryDispose: false);
    private static readonly ExpiringDictionary<string, object> _fileLocks = new(comparer: StringComparer.OrdinalIgnoreCase, tryDispose: false);
    private static readonly ArrayPool<byte> _bytePool = ArrayPool<byte>.Shared;
    /// <summary>
    /// 获取指定目录下所有文件信息
    /// </summary>
    /// <param name="directoryPath">目录路径</param>
    /// <returns>包含文件信息的列表</returns>
    public static OperResult<string[]> GetLogFiles(string directoryPath)
    {
        OperResult<string[]> result = new(); // 初始化结果对象
        directoryPath = Path.Combine(directoryPath);
        // 检查目录是否存在
        if (!Directory.Exists(directoryPath))
        {
            result.OperCode = 999;
            result.ErrorMessage = $"Directory {directoryPath} does not exist.";
            return result;
        }

        // 获取目录下所有文件路径
        var files = Directory.GetFiles(directoryPath);

        // 如果文件列表为空，则返回空列表
        if (files == null || files.Length == 0)
        {
            result.OperCode = 999;
            result.ErrorMessage = "No log files found.";
            return result;
        }


        // 获取文件信息并按照最后写入时间降序排序
        var fileInfos = files.Select(filePath => new FileInfo(filePath))
                             .OrderByDescending(x => x.LastWriteTime)
                             .Select(x =>
                             {
                                 return Path.GetRelativePath(Directory.GetCurrentDirectory(), x.FullName);
                             })
                             .ToArray();
        result.OperCode = 0;
        result.Content = fileInfos;
        return result;
    }

    /// <summary>
    /// 获取最后的日志数据。
    /// </summary>
    /// <param name="file">日志文件路径。</param>
    /// <param name="logLevel">日志级别。</param>
    /// <param name="lineCount">行数。</param>
    /// <returns>日志数据结果。</returns>
    public static OperResult<LogData[]> LastLogData(string file, TouchSocket.Core.LogLevel logLevel, int lineCount = 200)
    {
        if (!File.Exists(file))
            return new OperResult<LogData[]>("The file path is invalid");
        if (lineCount <= 0)
            return new OperResult<LogData[]>() { Content = [] };

        var fileLock = _fileLocks.GetOrAdd(file, static _ => new object());
        lock (fileLock)
        {
            try
            {
                var fileInfo = new FileInfo(file);
                var length = fileInfo.Length;
                var cacheKey = (file, logLevel, lineCount);
                if (_cache.TryGetValue(cacheKey, out var cachedData))
                {
                    if (cachedData != null && cachedData.Length == length)
                    {
                        return new OperResult<LogData[]>() { Content = cachedData.LogDatas };
                    }
                    else
                    {
                        _cache.TryRemove(cacheKey);
                    }
                }

                using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, FileOptions.RandomAccess);
                var result = ReadLogsInverse(fs, logLevel, lineCount, length);

                _cache.TryAdd(cacheKey, new LogDataCache
                {
                    LogDatas = result,
                    Length = length,
                });

                return new OperResult<LogData[]>() { Content = result };
            }
            catch (Exception ex)
            {
                return new OperResult<LogData[]>(ex);
            }
        }
    }

    private static LogData[] ReadLogsInverse(FileStream fs, TouchSocket.Core.LogLevel logLevel, int lineCount, long length)
    {
        long ps = 0; // 保存起始位置
        using ValueListBuilder<LogData> result = new(); // 存储读取的文本内容

        if (ps <= 0) // 如果起始位置小于等于0，将起始位置设置为文件长度
            ps = length - 1;

        int rCount = 0;
        // 循环读取指定行数的文本内容
        while (true)
        {
            ps = InverseReadRow(fs, ps, out var value); // 使用逆序读取

            if (ParseLogLine(value.AsSpan(), out var log))
            {
                if (log.LogLevel >= logLevel)
                {
                    rCount++;
                    result.Add(log);
                }
            }

            if (rCount >= lineCount)
            {
                break;
            }
            if (ps <= 0) // 如果已经读取到文件开头则跳出循环
            {
                break;
            }
        }

        return result.AsSpan().ToArray(); // 返回解析结果
    }

    /// <summary>从字节游标向前读取一页日志；单行只分配指定预览长度，超长行仍能继续向前翻页。</summary>
    /// <param name="file">正在写入或已经关闭的文本日志文件。</param>
    /// <param name="beforeOffset">上一页返回的起始位置；空值表示文件末尾。</param>
    /// <param name="lineCount">当前页最多保留的有效记录数。</param>
    /// <param name="maxLineBytes">每条预览最多解码的字节数，不限制原始日志写入。</param>
    /// <param name="cancellationToken">停止扫描大行或用户离开页面时取消读取。</param>
    public static LogFilePage ReadPage(string file, long? beforeOffset = null, int lineCount = 200, int maxLineBytes = 4096, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lineCount);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLineBytes, 128);
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.RandomAccess);
        var length = stream.Length;
        var cursor = beforeOffset ?? length;
        if (cursor < 0 || cursor > length) throw new ArgumentOutOfRangeException(nameof(beforeOffset));
        if (cursor == 0) return new([], 0, length);
        const int blockSize = 65536;
        var block = _bytePool.Rent(blockSize);
        var preview = _bytePool.Rent(maxLineBytes);
        try
        {
            var entries = new List<LogFileEntry>(Math.Min(lineCount, 200));
            var rowEnd = cursor;
            stream.Position = cursor - 1;
            var skipIncompleteTail = stream.ReadByte() != '\n';
            while (cursor > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var start = Math.Max(0, cursor - blockSize);
                stream.Position = start;
                var read = stream.Read(block, 0, (int)(cursor - start));
                for (var index = read - 1; index >= 0; index--)
                {
                    if (block[index] != '\n') continue;
                    var delimiter = start + index;
                    if (skipIncompleteTail) skipIncompleteTail = false;
                    else if (rowEnd > delimiter + 1)
                    {
                        var entry = ReadEntry(stream, delimiter + 1, rowEnd - delimiter - 1, preview, maxLineBytes);
                        if (entry != null) entries.Add(entry);
                        if (entries.Count == lineCount) return new(entries.ToArray(), delimiter + 1, length);
                    }
                    rowEnd = delimiter;
                }
                cursor = start;
            }
            if (!skipIncompleteTail && rowEnd > 0)
            {
                var entry = ReadEntry(stream, 0, rowEnd, preview, maxLineBytes);
                if (entry != null) entries.Add(entry);
            }
            return new(entries.ToArray(), 0, length);
        }
        finally { _bytePool.Return(block); _bytePool.Return(preview); }
    }

    /// <summary>按原始位置解码一条有界预览，与常规日志读取共用转义解析。</summary>
    private static LogFileEntry? ReadEntry(FileStream stream, long offset, long length, byte[] buffer, int maximum)
    {
        stream.Position = offset;
        var requested = (int)Math.Min(length, maximum);
        var count = 0;
        while (count < requested)
        {
            var read = stream.Read(buffer, count, requested - count);
            if (read == 0) break;
            count += read;
        }
        var truncated = length > count;
        if (truncated)
        {
            var lead = count - 1;
            while (lead > 0 && (buffer[lead] & 0xC0) == 0x80) lead--;
            var width = buffer[lead] < 0x80 ? 1 : buffer[lead] < 0xE0 ? 2 : buffer[lead] < 0xF0 ? 3 : 4;
            if (count - lead < width) count = lead;
        }
        var text = Encoding.UTF8.GetString(buffer, 0, count).TrimEnd('\r');
        return ParseLogLine(text.AsSpan(), out var data) ? new(data, offset, length, truncated) : null;
    }

    private static long InverseReadRow(FileStream fs, long position, out string value, int maxRead = 102400)
    {
        value = string.Empty;

        if (fs.Length == 0)
            return 0;

        const int blockSize = 4096;

        long pos = position;

        byte[] block = _bytePool.Rent(blockSize);
        byte[] result = _bytePool.Rent(maxRead);

        int resultIndex = 0;

        try
        {
            while (pos >= 0)
            {
                int readSize = (int)Math.Min(blockSize, pos + 1);
                long readStart = pos - readSize + 1;

                fs.Position = readStart;
                int read = fs.Read(block, 0, readSize);

                for (int i = read - 1; i >= 0; i--)
                {
                    byte b = block[i];

                    if (b == '\n')
                    {
                        pos = readStart + i - 1;
                        goto FOUND;
                    }

                    if (resultIndex >= maxRead)
                    {
                        pos = -1;
                        break;
                    }

                    result[resultIndex++] = b;
                }

                pos -= readSize;
            }

        FOUND:

            if (resultIndex > 0)
            {
                Array.Reverse(result, 0, resultIndex);

                value = Encoding.UTF8.GetString(result, 0, resultIndex).TrimEnd('\r');
            }

            return pos;
        }
        finally
        {
            _bytePool.Return(block);
            _bytePool.Return(result);
        }
    }
    private static bool ParseLogLine(ReadOnlySpan<char> line, out LogData log)
    {
        log = default!;
        // 移除开头的 BOM 字符
        if (line.Length > 0 && line[0] == '\uFEFF')
        {
            line = line.Slice(1);
        }

        int p1 = line.IndexOf('\t');
        if (p1 < 0) return false;

        int p2 = line.Slice(p1 + 1).IndexOf('\t');
        if (p2 < 0) return false;
        p2 += p1 + 1;

        int p3 = line.Slice(p2 + 1).IndexOf('\t');
        if (p3 >= 0)
            p3 += p2 + 1;

        int p4 = -1;
        if (p3 >= 0)
        {
            p4 = line.Slice(p3 + 1).IndexOf('\t');
            if (p4 >= 0)
                p4 += p3 + 1;
        }

        ReadOnlySpan<char> timeSpan = line.Slice(0, p1);
        ReadOnlySpan<char> levelSpan = line.Slice(p1 + 1, p2 - p1 - 1);
        ReadOnlySpan<char> sourceSpan = default;
        ReadOnlySpan<char> msgSpan = default;
        ReadOnlySpan<char> exSpan = default;

        if (p4 >= 0)
        {
            sourceSpan = line.Slice(p2 + 1, p3 - p2 - 1);
            msgSpan = line.Slice(p3 + 1, p4 - p3 - 1);
            exSpan = line.Slice(p4 + 1);
        }
        else if (p3 >= 0)
        {
            sourceSpan = line.Slice(p2 + 1, p3 - p2 - 1);
            msgSpan = line.Slice(p3 + 1);
        }
        else
        {
            sourceSpan = line.Slice(p2 + 1);
        }

        if (!Enum.TryParse(levelSpan, out LogLevel level))
            level = LogLevel.Info;

        log = new LogData
        {
            LogTime = timeSpan.ToString(),
            LogLevel = level,
            Source = Unescape(sourceSpan),
            Message = Unescape(msgSpan),
            ExceptionString = exSpan.IsEmpty ? null : Unescape(exSpan)
        };

        return true;
    }
    private static string Unescape(ReadOnlySpan<char> span)
    {
        if (span.IndexOf('\\') < 0)
            return span.ToString();

        using var vsb = new ValueStringBuilder(stackalloc char[256]);

        for (int i = 0; i < span.Length; i++)
        {
            if (span[i] == '\\' && i + 1 < span.Length)
            {
                char next = span[i + 1];

                switch (next)
                {
                    case 't':
                        vsb.Append('\t');
                        i++;
                        continue;
                    case 'n':
                        vsb.Append('\n');
                        i++;
                        continue;
                    case 'r':
                        vsb.Append('\r');
                        i++;
                        continue;
                    case '\\':
                        vsb.Append('\\');
                        i++;
                        continue;
                }
            }

            vsb.Append(span[i]);
        }

        return vsb.ToString();
    }
}
