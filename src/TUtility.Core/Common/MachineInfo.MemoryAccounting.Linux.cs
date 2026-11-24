using System.Globalization;

namespace TUtility;

/// <summary>读取当前控制组计费与整机缓存，两个范围均不归入进程独占内存。</summary>
public partial class MachineInfo
{
    /// <summary>控制组位置根据实际挂载根解析，支持主机目录、容器命名空间和内存控制器挂载。</summary>
    internal static ContainerMemorySnapshot ReadContainerMemory()
    {
        try
        {
            var location = ResolveController(File.ReadAllLines("/proc/self/cgroup"), File.ReadAllLines("/proc/self/mountinfo"));
            if (location is null) return new();
            var (directory, version) = location.Value;
            using var reader = File.OpenText(Path.Combine(directory, "memory.stat"));
            var values = ReadValues(reader, false);
            var usage = ReadNumber(Path.Combine(directory, version == "v2" ? "memory.current" : "memory.usage_in_bytes"));
            var limitText = File.ReadAllText(Path.Combine(directory, version == "v2" ? "memory.max" : "memory.limit_in_bytes")).Trim();
            var limit = long.TryParse(limitText, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) && parsed >= 0 ? parsed : (long?)null;
            var unlimited = version == "v2" ? limitText == "max" : limit >= 0x7ffffffffffff000;
            var fields = version == "v2"
                ? new[] { ("containerAnonymous", "anon"), ("containerFile", "file"), ("containerMapped", "file_mapped"), ("containerShared", "shmem"),
                    ("containerKernel", "kernel"), ("containerStacks", "kernel_stack"), ("containerPageTables", "pagetables"), ("containerSockets", "sock"),
                    ("containerSlab", "slab"), ("containerInactiveFile", "inactive_file") }
                : new[] { ("containerAnonymous", "total_rss"), ("containerFile", "total_cache"), ("containerMapped", "total_mapped_file"),
                    ("containerShared", "total_shmem"), ("containerInactiveFile", "total_inactive_file") };
            return new()
            {
                Status = usage.HasValue ? HealthReadStatus.Ok : HealthReadStatus.Failed,
                Version = version,
                UsageBytes = usage,
                LimitBytes = unlimited ? null : limit,
                LimitUnlimited = unlimited,
                Metrics = fields.Select(field => Metric(field.Item1, values.GetValueOrDefault(field.Item2), $"cgroup {version} memory.stat:{field.Item2}")).ToArray()
            };
        }
        catch (UnauthorizedAccessException) { return new() { Status = HealthReadStatus.Denied }; }
        catch (IOException) { return new() { Status = HealthReadStatus.Failed }; }
    }

    /// <summary>整机缓存、共享内存和可回收内核缓存分别保留原始指标，不自行相加或扣减。</summary>
    internal static HealthMetric[] ReadHostMemory()
    {
        try
        {
            using var reader = File.OpenText("/proc/meminfo");
            var values = ReadValues(reader, true);
            return new[] { ("hostCached", "Cached"), ("hostBuffers", "Buffers"), ("hostReclaimable", "SReclaimable"), ("hostShared", "Shmem"),
                ("hostSlab", "Slab"), ("hostStacks", "KernelStack"), ("hostPageTables", "PageTables") }
                .Select(field => Metric(field.Item1, values.GetValueOrDefault(field.Item2), $"/proc/meminfo:{field.Item2}")).ToArray();
        }
        catch (UnauthorizedAccessException) { return [new("hostMemoryAccounting", null, null, "B", HealthReadStatus.Denied, "/proc/meminfo")]; }
        catch (IOException) { return [new("hostMemoryAccounting", null, null, "B", HealthReadStatus.Failed, "/proc/meminfo")]; }
    }

    /// <summary>内核统计缺失项保留空值，千字节单位显式换算为字节。</summary>
    internal static Dictionary<string, long?> ReadValues(TextReader reader, bool kibibytes)
    {
        var values = new Dictionary<string, long?>(StringComparer.Ordinal);
        for (var count = 0; count < 1024 && reader.ReadLine() is { } line; count++)
        {
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || (kibibytes && (parts.Length != 3 || parts[2] != "kB"))
                || !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value < 0) continue;
            if (kibibytes && value > long.MaxValue / 1024) continue;
            values[parts[0].TrimEnd(':')] = kibibytes ? value * 1024 : value;
        }
        return values;
    }

    /// <summary>按挂载根与成员路径求交，只读取进程所属目录，不把根控制组误当成容器。</summary>
    internal static (string Directory, string Version)? ResolveController(IEnumerable<string> membership, IEnumerable<string> mounts)
    {
        var groups = membership.Select(line => line.Split(':', 3)).Where(parts => parts.Length == 3).ToArray();
        foreach (var mount in mounts)
        {
            var parts = mount.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var separator = Array.IndexOf(parts, "-");
            if (separator < 6 || separator + 3 >= parts.Length) continue;
            var unified = parts[separator + 1] == "cgroup2";
            if (!unified && (parts[separator + 1] != "cgroup" || !parts[separator + 3].Split(',').Contains("memory"))) continue;
            var group = groups.FirstOrDefault(entry => unified ? entry[0] == "0" && entry[1].Length == 0 : entry[1].Split(',').Contains("memory"));
            if (group is null) continue;
            var root = UnescapeMount(parts[3]).TrimEnd('/');
            var path = group[2];
            string relative;
            if (path == "/") relative = string.Empty;
            else if (root.Length == 0) relative = path.TrimStart('/');
            else if (path == root) relative = string.Empty;
            else if (path.StartsWith(root + "/", StringComparison.Ordinal)) relative = path[(root.Length + 1)..];
            else continue;
            if (relative.Split('/').Any(part => part is "." or "..")) continue;
            var mountPath = UnescapeMount(parts[4]);
            if (!mountPath.StartsWith('/')) continue;
            return (Path.Combine(mountPath, relative), unified ? "v2" : "v1");
        }
        return null;
    }

    /// <summary>只还原挂载信息规定的四种八进制转义。</summary>
    private static string UnescapeMount(string text) => text.Replace("\\040", " ", StringComparison.Ordinal)
        .Replace("\\011", "\t", StringComparison.Ordinal).Replace("\\012", "\n", StringComparison.Ordinal).Replace("\\134", "\\", StringComparison.Ordinal);

    /// <summary>控制器数字文件不接受负数、溢出或文本哨兵值。</summary>
    private static long? ReadNumber(string path) => long.TryParse(File.ReadAllText(path).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value >= 0 ? value : null;

    /// <summary>缺少内核字段时显示未提供，而不是伪造零字节。</summary>
    private static HealthMetric Metric(string key, long? value, string source) => new(key, null, value, "B", value.HasValue ? HealthReadStatus.Ok : HealthReadStatus.Unsupported, source);
}
