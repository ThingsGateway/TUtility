using System.Diagnostics;
using System.Globalization;

namespace TUtility;

/// <summary>从当前进程的内核映射统计读取驻留、共享分摊和交换量，不读取任何映射载荷。</summary>
public partial class MachineInfo
{
    /// <summary>受限环境下仍返回准确缺测原因，不将无法读取的映射显示为零。</summary>
    internal static ProcessMemoryBreakdown ReadLinuxMappings()
    {
        try
        {
            using var reader = File.OpenText("/proc/self/smaps");
            return ReadLinuxMappings(reader);
        }
        catch (UnauthorizedAccessException) { return new() { Status = HealthReadStatus.Denied, Source = "/proc/self/smaps" }; }
        catch (IOException) { return new() { Status = HealthReadStatus.Failed, Source = "/proc/self/smaps" }; }
    }

    /// <summary>用十六 KiB 栈缓冲流式分行并只物化文件名；超长行停止采样，只解析参与统计的千字节字段。</summary>
    internal static ProcessMemoryBreakdown ReadLinuxMappings(TextReader reader)
    {
        var started = TUtility.ValueStopwatch.StartNew();
        var totals = new MemoryMappingAccumulator();
        var kind = "Other";
        var name = string.Empty;
        var executable = false;
        long resident = 0, privateResident = 0, proportional = 0, swap = 0;
        long? virtualBytes = null;
        var found = false;
        var hasRss = false;
        var hasPss = false;
        var allPss = true;
        var allRss = true;
        var lines = 0;
        Span<Range> headerFields = stackalloc Range[6];
        Span<char> buffer = stackalloc char[8192];
        var offset = 0;
        var buffered = 0;
        var endOfFile = false;
        while (true)
        {
            var remaining = buffer[offset..buffered];
            var newline = remaining.IndexOf('\n');
            if (newline < 0 && !endOfFile)
            {
                remaining.CopyTo(buffer);
                buffered = remaining.Length; offset = 0;
                if (buffered == buffer.Length) return totals.Complete("/proc/self/smaps", false, false, null, true);
                var read = reader.Read(buffer[buffered..]);
                buffered += read; endOfFile = read == 0;
                continue;
            }
            if (remaining.IsEmpty) break;
            var line = (newline >= 0 ? remaining[..newline] : remaining).TrimEnd('\r');
            offset += newline >= 0 ? newline + 1 : remaining.Length;
            if (++lines > 262144 || ((lines & 255) == 0 && started.GetElapsedTime().TotalSeconds > 2))
                return totals.Complete("/proc/self/smaps", false, false, null, true);
            var space = line.IndexOf(' ');
            var dash = line.IndexOf('-');
            if (dash > 0 && space > dash && ulong.TryParse(line[..dash], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
            {
                if (found)
                {
                    totals.Add(kind, name, resident, privateResident, hasPss ? proportional : null, executable, virtualBytes);
                    allPss &= hasPss; allRss &= hasRss;
                }
                var header = line;
                var parts = header.Split(headerFields, ' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts < 5) return totals.Complete("/proc/self/smaps", false, false, null, true);
                var path = parts == 6 ? header[headerFields[5]].Trim() : ReadOnlySpan<char>.Empty;
                name = path.StartsWith("/", StringComparison.Ordinal) ? MemoryMappingAccumulator.FileName(path) : string.Empty;
                executable = header[headerFields[1]].Contains('x');
                kind = path.StartsWith("[stack", StringComparison.Ordinal) ? "Stack"
                    : name.Length == 0 ? "Anonymous"
                    : name.StartsWith("memfd:", StringComparison.Ordinal) ? "MemoryFile"
                    : executable || name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".so", StringComparison.Ordinal) || name.Contains(".so.", StringComparison.Ordinal)
                        || name is "dotnet" || name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? "Image" : "MappedFile";
                resident = privateResident = proportional = 0;
                virtualBytes = null;
                hasRss = hasPss = false; found = true;
                continue;
            }
            var colon = line.IndexOf(':');
            if (!found || colon < 0) continue;
            var field = line[..colon];
            if (field is not ("Size" or "Rss" or "Pss" or "Private_Clean" or "Private_Dirty" or "Swap")) continue;
            var value = line[(colon + 1)..].Trim();
            if (!value.EndsWith(" kB", StringComparison.Ordinal)
                || !long.TryParse(value[..^3].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var kibibytes)
                || kibibytes < 0 || kibibytes > long.MaxValue / 1024) continue;
            var bytes = kibibytes * 1024;
            switch (field)
            {
                case "Size": virtualBytes = bytes; break;
                case "Rss": resident = bytes; hasRss = true; break;
                case "Pss": proportional = bytes; hasPss = true; break;
                case "Private_Clean" or "Private_Dirty": privateResident += bytes; break;
                case "Swap": swap += bytes; break;
            }
        }
        if (found) totals.Add(kind, name, resident, privateResident, hasPss ? proportional : null, executable, virtualBytes);
        return totals.Complete("/proc/self/smaps", found && allRss && hasRss, allPss && hasPss, swap, true);
    }
}
