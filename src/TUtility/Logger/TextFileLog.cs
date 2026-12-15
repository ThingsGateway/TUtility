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
    private string _ext = "log";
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
        _ext = Path.GetExtension(FileFormat);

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

    /// <summary>获取日志文件路径</summary>
    /// <returns></returns>
    internal string? GetLogFile(int appendBytes = 0)
    {
        // 单日志文件
        if (_isFile) return LogPath;
        Directory.CreateDirectory(LogPath);
        // 目录多日志文件
        var baseFile = Path.Combine(LogPath, string.Format(FileFormat, TimerX.Now, LogLevel));

        // 不限制大小
        if (MaxMegabytes == 0) return baseFile;

        var maxBytes = MaxMegabytes * 1024L * 1024L;

        if (!String.Equals(_cachedLogBaseFile, baseFile, StringComparison.OrdinalIgnoreCase))
        {
            _cachedLogBaseFile = baseFile;
            _cachedLogFile = null;
        }

        if (!String.IsNullOrEmpty(_cachedLogFile))
        {
            try
            {
                if (File.Exists(_cachedLogFile) && new FileInfo(_cachedLogFile).Length + appendBytes < maxBytes)
                    return _cachedLogFile;
            }
            catch
            {
            }

            _cachedLogFile = null;
        }

        string? latestFile = null;
        long latestLen = 0;
        DateTime latestTime = DateTime.MinValue;

        foreach (var path in Directory.EnumerateFiles(LogPath, $"*{_ext}", SearchOption.TopDirectoryOnly))
        {
            try
            {
                // 使用 File.GetLastWriteTimeUtc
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
                latestLen = new FileInfo(latestFile).Length;
                if (latestLen + appendBytes < maxBytes)
                {
                    _cachedLogFile = latestFile;
                    return latestFile;
                }
            }
            catch { }
        }

        var dir = Path.GetDirectoryName(baseFile);
        var nameWithoutExt = Path.GetFileNameWithoutExtension(baseFile);


        // 依序找下一个可用文件
        // 优化循环逻辑，提前计算好固定部分

        for (var i = 1; i < 1024; i++)
        {
            using var sb = new ValueStringBuilder(256);
            sb.Append(dir);
            sb.Append(Path.DirectorySeparatorChar);
            sb.Append(nameWithoutExt);
            if (i > 1)
            {
                sb.Append('_');
                sb.Append(i.ToString());
            }
            sb.Append(_ext);

            var nextFile = sb.ToString();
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

    /// <summary>写文件</summary>
    private void WriteFile()
    {
        lock (_writeSyncRoot)
        {
            if (_Logs.IsEmpty) return;

            var writer = LogWriter;

            var logFile = GetLogFile();
            if (string.IsNullOrEmpty(logFile)) return;
            var now = TimerX.Now;

            if (!_isFile && logFile != CurrentLogFile)
            {
                writer.SafeDispose();
                writer = null;

                CurrentLogFile = logFile;
                _logFileError = 0;
            }

            // 错误过多时不再尝试创建日志文件。下一天更换日志文件名后，将会再次尝试
            if (writer == null && _logFileError >= 3) return;

            // 初始化日志读写器
            writer ??= InitLog(logFile);
            if (writer == null) return;
            var writtenBytes = writer.BaseStream.Length;
            var maxBytes = MaxMegabytes * 1024L * 1024L;
            try
            {
                // 依次把队列日志写入文件
                while (true)
                {
                    string? str = null;

                    if (!_Logs.TryDequeue(out str))
                    {
                        break;
                    }

                    Interlocked.Decrement(ref _logCount);

                    var entryBytes = Encoding.UTF8.GetByteCount(str) + Encoding.UTF8.GetByteCount(Environment.NewLine);
                    if (!_isFile && MaxMegabytes > 0 && writtenBytes > 0 && writtenBytes + entryBytes > maxBytes)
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

                    // 写日志。TextWriter.WriteLine内需要拷贝，浪费资源
                    //writer.WriteLine(str);
                    writer.Write(str);
                    writer.WriteLine();
                    writtenBytes += entryBytes;
                }

                // 写完一批后，刷一次磁盘
                writer.Flush();
            }
            catch (ObjectDisposedException)
            {

            }
            // 连续5秒没日志，就关闭
            _NextClose = now.AddSeconds(5);

        }
    }
    private void DoWrite(Object? state) => WriteFile();

    /// <summary>关闭文件</summary>
    private void DoWriteAndClose(Object? state)
    {
        lock (_writeSyncRoot)
        {
            WriteAndClose(_NextClose);
            if (!_isFile && Backups > 0)
            {
                DirectoryInfo? di = new DirectoryInfo(LogPath);
                if (di.Exists)
                {
                    try
                    {
                        foreach (var item in di.EnumerateFiles("*.del"))
                        {
                            item.Delete();
                        }
                    }
                    catch { }

                    var ext = Path.GetExtension(FileFormat);
                    var fis = di.EnumerateFiles($"*{ext}")
                               .OrderByDescending(e => string.Equals(e.FullName, CurrentLogFile, StringComparison.OrdinalIgnoreCase))
                               .ThenByDescending(e => e.LastWriteTimeUtc)
                               .Skip(Backups);

                    foreach (var item in fis)
                    {
                        WriteLog(Microsoft.Extensions.Logging.LogLevel.Information, null, string.Format("The log file has reached the maximum limit of {0}, delete {1}, size {2:N0} Byte", Backups, item.Name, item.Length), null);
                        try
                        {
                            item.Delete();
                        }
                        catch
                        {
                            try
                            {
                                item.MoveTo(item.FullName + ".del");
                            }
                            catch
                            {
                            }
                        }
                    }
                }
            }
        }
    }

    /// <summary>写入队列日志并关闭文件</summary>
    protected virtual void WriteAndClose(DateTime closeTime)
    {
        lock (_writeSyncRoot)
        {
            WriteFile();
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
