using Microsoft.Extensions.Logging;

using System.Globalization;
using System.Text;

namespace TUtility.Log;

/// <summary>按写入模板识别本组日志的首卷和编号卷，历史日期与等级共用备份额度。</summary>
internal sealed class LogFilePattern
{
    /// <summary>首卷没有编号，后续卷从 2 开始。</summary>
    internal const int MaxVolumeNumber = 1023;

    /// <summary>选卷和清理使用相同的文件名比较规则。</summary>
    internal static readonly StringComparison Comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    /// <summary>原始复合格式用于回写校验，避免将相似的日期文本误判为日志。</summary>
    private readonly string _format;

    /// <summary>每轮清理按模板展开一次，目录中所有候选共用。</summary>
    private readonly (LogLevel Level, string Current, string? DatePattern)[] _names;

    /// <summary>只查找模板实际包含的目录层数，普通文件名仅扫描日志目录本身。</summary>
    internal int DirectoryDepth => _names[0].Current.AsSpan().Count('/');

    /// <summary>仅当模板引用等级时才需要识别其他等级留下的卷。</summary>
    internal LogFilePattern(string format, DateTime now, LogLevel level)
    {
        _format = format;
        LogLevel[] levels = format.Contains("{1", StringComparison.Ordinal) ? Enum.GetValues<LogLevel>() : [level];
        _names = new (LogLevel, string, string?)[levels.Length];
        for (var i = 0; i < levels.Length; i++)
        {
            var current = NormalizePath(string.Format(format, now, levels[i]));
            _names[i] = (levels[i], current, GetDatePattern(format, levels[i]));
        }
    }

    /// <summary>续写时只匹配当前日期和等级的实际文件名。</summary>
    internal static bool IsCurrentVolume(ReadOnlySpan<char> path, ReadOnlySpan<char> baseName, ReadOnlySpan<char> extension)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        if (!name.StartsWith(baseName, Comparison) || !Path.GetExtension(path).Equals(extension, Comparison))
            return false;

        var suffix = name[baseName.Length..];
        return suffix.IsEmpty || IsVolumeSuffix(suffix);
    }

    /// <summary>先匹配完整文件名，只有扩展名前的合法卷号可以剥离，日期末尾的数字仍属于日期。</summary>
    internal bool Matches(string relativePath)
    {
        var path = NormalizePath(relativePath);
        if (MatchesBaseFile(path)) return true;
        var extension = Path.GetExtension(path.AsSpan());
        var stem = path.AsSpan(..^extension.Length);
        var index = stem.LastIndexOf('_');
        return index >= 0 && IsVolumeSuffix(stem[index..]) && MatchesBaseFile(string.Concat(stem[..index], extension));
    }

    /// <summary>按命名日期识别历史卷，文件的修改时间只用于排序。</summary>
    private bool MatchesBaseFile(string path)
    {
        foreach (var (level, current, pattern) in _names)
        {
            if (path.Equals(current, Comparison)) return true;
            if (pattern != null && DateTime.TryParseExact(path, pattern, CultureInfo.CurrentCulture, DateTimeStyles.None, out var date)
                && path.Equals(NormalizePath(string.Format(_format, date, level)), Comparison)) return true;
        }
        return false;
    }

    /// <summary>卷号没有前导零，且不能超过写入端可分配的最大编号。</summary>
    private static bool IsVolumeSuffix(ReadOnlySpan<char> suffix) =>
        suffix.Length > 1 && suffix[0] == '_' && suffix[1] != '0'
        && int.TryParse(suffix[1..], NumberStyles.None, CultureInfo.InvariantCulture, out var number)
        && number is >= 2 and <= MaxVolumeNumber;

    /// <summary>Windows 上的两种目录分隔符表示同一路径，其他平台保留文件名中的反斜杠。</summary>
    private static string NormalizePath(string value) => value.Replace(Path.DirectorySeparatorChar, '/');

    /// <summary>由复合格式化器解析日期占位符，使用文件名无法包含的空字符分隔日期格式与字面文本。</summary>
    private readonly struct DateToken : IFormattable
    {
        /// <summary>保留时间格式，省略格式时使用日期时间的默认常规格式。</summary>
        public string ToString(string? format, IFormatProvider? formatProvider) => "\0" + (string.IsNullOrEmpty(format) ? "G" : format) + "\0";
    }

    /// <summary>将目录、固定前后缀和等级按字面量匹配，只有时间占位符参与日期解析。</summary>
    private static string? GetDatePattern(string format, LogLevel level)
    {
        var parts = string.Format(format, new DateToken(), level).Split('\0');
        if (parts.Length == 1) return null;
        var pattern = new StringBuilder();
        for (var i = 0; i < parts.Length; i++)
        {
            var part = parts[i];
            if (i % 2 == 0)
            {
                foreach (var c in NormalizePath(part)) pattern.Append('\\').Append(c);
            }
            else
            {
                pattern.Append(part.Length == 1 ? DateTimeFormatInfo.CurrentInfo.GetAllDateTimePatterns(part[0])[0] : part);
            }
        }
        return pattern.ToString();
    }
}
