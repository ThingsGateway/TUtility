using System.Collections.Concurrent;
using System.Text;

using TouchSocket.Core;

namespace TUtility.Log;

/// <summary>文本文件日志类。提供向文本文件写日志的能力</summary>
public class TextFileLog : Logger
{
    #region 属性
    /// <summary>日志目录</summary>
    public String LogPath { get; set; } = "XTrace";

    /// <summary>日志文件格式。默认{0:yyyy_MM_dd}.log</summary>
#pragma warning disable CT0003 // String contains placeholders but is not interpolated
    public String FileFormat { get; set; } = "{0:yyyy_MM_dd}.log";
#pragma warning restore CT0003 // String contains placeholders but is not interpolated

    /// <summary>日志文件上限。超过上限后拆分新日志文件，默认5MB，0表示不限制大小</summary>
    public Int32 MaxMegabytes { get; set; } = 5;

    /// <summary>日志文件备份。超过备份数后，最旧的文件将被删除，默认10，0表示不限制个数</summary>
    public Int32 Backups { get; set; } = 10;

    /// <summary>单条记录的 UTF-8 字节上限，正数启用截断，0 不限制单条长度。</summary>
    public int MaxEntryBytes { get; set; }

    /// <summary>待写条数预算，必须为正数；调低后保留已有待办，降到新预算前拒绝新日志。</summary>
    public int QueueCapacity
    {
        get => _queueCapacity;
        set
        {
            if (value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value), "Log queue capacity must be positive.");
            _queueCapacity = value;
        }
    }

    /// <summary>独立实例的正数容量，允许宿主按现有配置方式设置。</summary>
    private volatile int _queueCapacity = 16384;

    /// <summary>尚未取出写入的条数，包含生产者已预占但尚未发布的日志。</summary>
    public int PendingCount => _logCount;

    /// <summary>因队列满载而拒绝的新日志累计条数。</summary>
    public long DroppedCount => Interlocked.Read(ref _droppedCount);

    /// <summary>
    /// 缓存字典的键。每个目录的日志实例应该只有一个
    /// </summary>
    public string CacheKey { get; private set; }

    private readonly Boolean _isFile;
    #endregion

    #region 构造
    /// <summary>该构造函数没有作用，为了继承而设置</summary>
#pragma warning disable CS8618 // 在退出构造函数时，不可为 null 的字段必须包含非 null 值。请考虑添加 "required" 修饰符或声明为可为 null。
    protected TextFileLog()
#pragma warning restore CS8618 // 在退出构造函数时，不可为 null 的字段必须包含非 null 值。请考虑添加 "required" 修饰符或声明为可为 null。
    {
    }

    /// <summary>
    /// 构造函数
    /// </summary>
    internal protected TextFileLog(String path, Boolean isfile, String? fileFormat = null)
    {
        LogPath = path;
        _isFile = isfile;

        var set = LoggerOptions.Current;
        QueueCapacity = set.LogQueueCapacity;
        if (!fileFormat.IsNullOrEmpty())
            FileFormat = fileFormat;
        else
            FileFormat = set.LogFileFormat;

        MaxMegabytes = set.LogFileMaxMegabytes;
        Backups = set.LogFileBackups;

        _Timer = new TimerX(DoWriteAndClose, null, 0_000, 5_000) { Async = true };
        _WriteTimer = new TimerX(DoWrite, null, 0_000, 1000) { Async = true };
    }

    private static readonly NonBlockingDictionary<String, TextFileLog> cache = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>每个目录的日志实例应该只有一个，所以采用静态创建</summary>
    /// <param name="path">日志目录或日志文件路径</param>
    /// <param name="fileFormat"></param>
    /// <returns></returns>
    public static TextFileLog Create(String path, String? fileFormat = null)
    {
        if (string.IsNullOrEmpty(path)) path = "Log";

        var key = path + fileFormat;
        return cache.GetOrAdd(key, k =>
        {
            var log = new TextFileLog(path, false, fileFormat);
            log.CacheKey = key;
            return log;
        });
    }

    /// <summary>每个目录的日志实例应该只有一个，所以采用静态创建</summary>
    /// <param name="path">日志目录或日志文件路径</param>
    /// <returns></returns>
    /// <exception cref="ArgumentNullException"></exception>
    public static TextFileLog CreateFile(String path)
    {
        if (string.IsNullOrEmpty(path)) throw new ArgumentNullException(nameof(path));

        return cache.GetOrAdd(path, k =>
        {
            var log = new TextFileLog(path, true);
            log.CacheKey = path;
            return log;
        });
    }
    /// <summary>
    /// 安全异步释放资源。
    /// </summary>
    /// <param name="disposing">是否正在释放。</param>
    protected override async Task SafetyDisposeAsync(bool disposing)
    {
        _Timer.Dispose();
        _WriteTimer.Dispose();
        WriteAndClose(DateTime.MinValue);
        DoWriteAndClose(null);
        cache.TryRemove(CacheKey, out _);
        await base.SafetyDisposeAsync(disposing).ConfigureAwait(false);
    }


    #endregion

    #region 内部方法
    private StreamWriter? LogWriter;
    private String? CurrentLogFile;
    private String? _cachedLogBaseFile;
    private String? _cachedLogFile;
    private Int32 _logFileError;

    /// <summary>初始化日志记录文件</summary>
    private StreamWriter? InitLog(String logfile)
    {
        try
        {
            logfile.EnsureDirectory(true);

            var stream = new FileStream(logfile, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            var utf8NoBom = new UTF8Encoding(false);  // 不写 BOM
            var writer = new StreamWriter(stream, utf8NoBom);
            _logFileError = 0;
            return LogWriter = writer;
        }
        catch (Exception ex)
        {
            _logFileError++;
            Console.WriteLine($"Failed to create log file: {ex}");
            return null;
        }
    }

    /// <summary>优先续写当前文件或它最近写入的编号卷，空间不足时选择首个空闲卷号。</summary>
    /// <remarks>格式中的子目录由 InitLog 在打开文件时创建，创建失败也计入同一文件的重试次数。</remarks>
    /// <param name="appendBytes">换卷或重试所需字节数。首次选卷传零，只要求文件还未写满。</param>
    internal string? GetLogFile(int appendBytes = 0)
    {
        // 单日志文件
        if (_isFile) return LogPath;
        var baseFile = Path.Combine(LogPath, string.Format(FileFormat, TimerX.Now, LogLevel));
        if (MaxMegabytes == 0)
        {
            Directory.CreateDirectory(LogPath);
            return baseFile;
        }

        var maxExistingBytes = MaxMegabytes * 1024L * 1024L - Math.Max(1, appendBytes);

        if (!String.Equals(_cachedLogBaseFile, baseFile, LogFilePattern.Comparison))
        {
            _cachedLogBaseFile = baseFile;
            _cachedLogFile = null;
        }

        if (!String.IsNullOrEmpty(_cachedLogFile))
        {
            try
            {
                var cached = new FileInfo(_cachedLogFile);
                if (cached.Exists && cached.Length <= maxExistingBytes)
                    return _cachedLogFile;
            }
            catch
            {
            }

            _cachedLogFile = null;
        }

        var dir = Path.GetDirectoryName(baseFile)!;
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(LogPath);
            _cachedLogFile = baseFile;
            return baseFile;
        }

        var baseName = Path.GetFileNameWithoutExtension(baseFile.AsSpan());
        var extension = Path.GetExtension(baseFile.AsSpan());
        string? latestFile = null;
        DateTime latestTime = DateTime.MinValue;

        foreach (var path in Directory.EnumerateFiles(dir, $"{baseName}*{extension}"))
        {
            if (!LogFilePattern.IsCurrentVolume(path, baseName, extension)) continue;
            try
            {
                var writeTime = File.GetLastWriteTimeUtc(path);
                if (writeTime > latestTime)
                {
                    latestTime = writeTime;
                    latestFile = path;
                }
            }
            catch
            {
                // 忽略异常（如权限或文件被删除）
            }
        }

        if (latestFile != null)
        {
            try
            {
                var latestLen = new FileInfo(latestFile).Length;
                if (latestLen <= maxExistingBytes)
                {
                    _cachedLogFile = latestFile;
                    return latestFile;
                }
            }
            catch { }
        }

        var prefix = baseFile.AsSpan(..^extension.Length);
        for (var i = 1; i <= LogFilePattern.MaxVolumeNumber; i++)
        {
            var nextFile = i == 1 ? baseFile : $"{prefix}_{i}{extension}";
            if (!File.Exists(nextFile))
            {
                _cachedLogFile = nextFile;
                return nextFile;
            }
        }

        return null;
    }

    #endregion

    #region 异步写日志
    private readonly TimerX _Timer;
    private readonly TimerX _WriteTimer;
    private readonly UltraMpscQueue<String> _Logs = new();
    private volatile Int32 _logCount;
    /// <summary>记录满载拒绝次数，避免再向已满的日志队列写诊断。</summary>
    private long _droppedCount;
    /// <summary>写入、轮转与关闭共享同一临界区，避免定时器关闭正在使用的文件。</summary>
    private readonly object _writeSyncRoot = new();
    private DateTime _NextClose;

    /// <summary>定时写入与主动刷盘共用文件锁，防止写入、轮转和关闭交错。</summary>
    private void DoWrite(Object? state)
    {
        lock (_writeSyncRoot) WriteFileLocked();
    }

    /// <summary>持锁写入本轮开始时的队列，避免持续入队阻塞刷盘、轮转和关闭。</summary>
    private void WriteFileLocked()
    {
        var remaining = _Logs.Count;
        if (remaining == 0 || !_Logs.TryPeek(out var str)) return;

        var maxBytes = _isFile ? 0 : MaxMegabytes * 1024L * 1024L;
        var newLineBytes = Environment.NewLine.Length;
        // 换卷失败后按队首大小重选文件，避免回到装不下这条日志的旧卷并重置失败次数。
        var retryBytes = _logFileError > 0 && maxBytes > 0 ? Encoding.UTF8.GetByteCount(str) + newLineBytes : 0;
        var logFile = GetLogFile(retryBytes);
        if (string.IsNullOrEmpty(logFile)) return;
        var now = TimerX.Now;

        if (!_isFile && logFile != CurrentLogFile)
        {
            LogWriter.SafeDispose();
            LogWriter = null;
            CurrentLogFile = logFile;
            _logFileError = 0;
        }

        // 同一文件连续打开失败三次后停止重试，切换文件时重新计数。
        if (_logFileError >= 3) return;

        var writer = LogWriter ?? InitLog(logFile);
        if (writer == null) return;
        var writtenBytes = maxBytes > 0 ? writer.BaseStream.Length : 0;
        try
        {
            do
            {
                var entryBytes = maxBytes > 0 ? Encoding.UTF8.GetByteCount(str) + newLineBytes : 0;
                if (writtenBytes > 0 && writtenBytes + entryBytes > maxBytes)
                {
                    writer.Flush();
                    writer.SafeDispose();
                    LogWriter = null;
                    var nextFile = GetLogFile(entryBytes);
                    if (string.IsNullOrEmpty(nextFile)) return;
                    CurrentLogFile = nextFile;
                    writer = InitLog(nextFile);
                    if (writer == null) return;
                    writtenBytes = writer.BaseStream.Length;
                }

                // 只有持写入锁的消费者会出队，换卷成功前保留队首及其容量。
                _Logs.TryDequeue(out _);
                Interlocked.Decrement(ref _logCount);
                writer.Write(str);
                writer.WriteLine();
                writtenBytes += entryBytes;
            } while (--remaining > 0 && _Logs.TryPeek(out str));

            // 写完一批后，刷一次磁盘
            writer.Flush();
        }
        catch (ObjectDisposedException)
        {
        }
        // 连续5秒没日志，就关闭
        _NextClose = now.AddSeconds(5);
    }

    /// <summary>关闭到期的写入器，持有写锁期间保留当前卷优先清理旧卷。</summary>
    private void DoWriteAndClose(Object? state)
    {
        lock (_writeSyncRoot)
        {
            WriteAndClose(_NextClose);
            var backups = Backups;
            if (!_isFile && backups > 0) TrimBackups(backups);
        }
    }

    /// <summary>只清理日志目录下属于当前命名模板的卷。固定子目录直接定位，日期目录按模板深度查找。</summary>
    /// <remarks>普通日志先于待删除文件识别，允许模板本身以 .del 结尾。重命名失败的旧卷留到下一轮重试。</remarks>
    private void TrimBackups(int backups)
    {
        var directory = new DirectoryInfo(LogPath);
        var format = FileFormat;
        if (!directory.Exists || Path.IsPathRooted(format)) return;
        while (true)
        {
            var separator = format.AsSpan().IndexOfAny(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (separator < 0 || format.AsSpan(0, separator).Contains('{')) break;
            var part = format[..separator];
            if (part == "..") return;
            directory = new DirectoryInfo(Path.Join(directory.FullName, part));
            if (!directory.Exists || directory.Attributes.HasFlag(FileAttributes.ReparsePoint)) return;
            format = format[(separator + 1)..];
        }

        var pattern = new LogFilePattern(format, TimerX.Now, LogLevel);
        var depth = pattern.DirectoryDepth;
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = depth > 0,
            MaxRecursionDepth = depth,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        var current = CurrentLogFile == null ? null : Path.GetFullPath(CurrentLogFile);
        var volumes = new List<FileInfo>();
        foreach (var item in directory.EnumerateFiles("*", options))
        {
            var path = depth == 0 ? item.Name : Path.GetRelativePath(directory.FullName, item.FullName);
            if (pattern.Matches(path)) volumes.Add(item);
            else if (path.EndsWith(".del", LogFilePattern.Comparison) && !item.FullName.Equals(current, LogFilePattern.Comparison)
                && pattern.Matches(path[..^4]))
            {
                try { item.Delete(); }
                catch { }
            }
        }

        if (volumes.Count <= backups) return;
        foreach (var item in volumes.OrderByDescending(e => string.Equals(e.FullName, current, LogFilePattern.Comparison))
                     .ThenByDescending(e => e.LastWriteTimeUtc).Skip(backups))
        {
            WriteLog(Microsoft.Extensions.Logging.LogLevel.Information, null, string.Format("The log file has reached the maximum limit of {0}, delete {1}, size {2:N0} Byte", backups, item.Name, item.Length), null);
            try
            {
                item.Delete();
            }
            catch
            {
                try { item.MoveTo(item.FullName + ".del"); }
                catch { }
            }
        }
    }

    /// <summary>写入队列日志并关闭文件</summary>
    protected virtual void WriteAndClose(DateTime closeTime)
    {
        lock (_writeSyncRoot)
        {
            WriteFileLocked();
            var writer = LogWriter;
            if (writer != null && closeTime < TimerX.Now)
            {
                writer.SafeDispose();
                LogWriter = null;
            }
        }
    }
    /// <summary>将当前待写日志刷新到文件，供诊断读取和正常退出使用；不会关闭日志或改变后续写入。</summary>
    public void Flush() => WriteAndClose(DateTime.MaxValue);
    #endregion

    #region 写日志

    /// <summary>
    /// 写入日志。
    /// </summary>
    /// <param name="logLevel">日志级别。</param>
    /// <param name="source">日志来源。</param>
    /// <param name="message">日志消息。</param>
    /// <param name="exception">异常信息。</param>
    protected virtual void WriteLog(Microsoft.Extensions.Logging.LogLevel logLevel, object? source, string message, Exception? exception)
    {
        if (!Check()) return;

        using var stringBuilder = new ValueStringBuilder();

        stringBuilder.Append(DateTime.UtcNow.ToString(DateTimeFormat));
        stringBuilder.Append('\t');
        stringBuilder.Append(logLevel.ToString());
        stringBuilder.Append('\t');
        stringBuilder.Append(EscapeTsvValue(source.ObjectToString()));
        stringBuilder.Append('\t');
        stringBuilder.Append(EscapeTsvValue(message));

        if (exception != null)
        {
            stringBuilder.Append('\t');
            stringBuilder.Append(EscapeTsvValue(exception.ToString()));
        }

        // 推入队列
        var data = stringBuilder.ToString();
        if (MaxEntryBytes > 0)
        {
            var maxEntryBytes = MaxMegabytes > 0 ? (int)Math.Min(MaxEntryBytes, MaxMegabytes * 1024L * 1024L - 2) : MaxEntryBytes;
            data = LimitEntry(data, Math.Max(64, maxEntryBytes));
        }
        Enqueue(data);

    }

    /// <summary>按 UTF-8 字节限制单条记录，保留完整字符并标记截断，避免大消息突破文件与倒序读取边界。</summary>
    private static string LimitEntry(string value, int maxBytes)
    {
        if (Encoding.UTF8.GetByteCount(value) <= maxBytes) return value;
        const string suffix = "...[truncated]";
        var availableBytes = maxBytes - suffix.Length;
        var lower = 0;
        var upper = Math.Min(value.Length, availableBytes);
        while (lower < upper)
        {
            var middle = lower + (upper - lower + 1) / 2;
            if (Encoding.UTF8.GetByteCount(value.AsSpan(0, middle)) <= availableBytes) lower = middle;
            else upper = middle - 1;
        }
        if (lower > 0 && char.IsHighSurrogate(value[lower - 1])) lower--;
        return string.Concat(value.AsSpan(0, lower), suffix);
    }
    private static string EscapeTsvValue(string? value)
    {
        return value?
            .Replace("\\", "\\\\")
            .Replace("\t", "\\t")
            .Replace("\n", "\\n")
            .Replace("\r", "\\r");
    }
    /// <inheritdoc/>
    public override void Log(Microsoft.Extensions.Logging.LogLevel logLevel, object source, string message, Exception exception)
    {
        if (logLevel < LogLevel)
        {
            return;
        }
        WriteLog(logLevel, source, message, exception);
    }
    /// <summary>
    /// 检查是否可以写日志
    /// </summary>
    /// <returns></returns>
    protected override bool Check()
    {
        if (_Timer.Disposed) return false;

        if (_logCount >= QueueCapacity)
        {
            Interlocked.Increment(ref _droppedCount);
            return false;
        }
        return true;
    }

    /// <summary>
    /// 原子预占容量后发布；停止期间不再接纳格式化中的旧调用，交错发布复用一次最终排空且不向业务抛出文件异常。
    /// </summary>
    /// <param name="data"></param>
    protected void Enqueue(string data)
    {
        while (true)
        {
            if (_Timer.Disposed) return;
            var count = _logCount;
            if (count >= QueueCapacity)
            {
                Interlocked.Increment(ref _droppedCount);
                return;
            }
            if (Interlocked.CompareExchange(ref _logCount, count + 1, count) == count)
                break;
        }
        _Logs.Enqueue(data);
        if (_Timer.Disposed)
        {
            try { WriteAndClose(DateTime.MinValue); }
            catch { }
        }
    }

    #endregion

    #region 辅助
    /// <summary>已重载。</summary>
    /// <returns></returns>
    public override String ToString() => $"{this.GetType().Name} {LogPath}";
    #endregion
}
