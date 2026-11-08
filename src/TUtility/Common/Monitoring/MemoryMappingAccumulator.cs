namespace TUtility;

/// <summary>汇总操作系统提供的驻留读数，仅保留有界的文件名分组，不推断原生分配所有者。</summary>
internal sealed class MemoryMappingAccumulator
{
    /// <summary>少量固定映射类型的完整统计。</summary>
    private readonly Dictionary<string, MappingTotals> _categories = new(StringComparer.Ordinal);
    /// <summary>同名文件按类别聚合，避免向浏览器暴露部署目录。</summary>
    private readonly Dictionary<(string Kind, string Name), MappingTotals> _files = new();
    /// <summary>仅累计匿名可执行驻留页，不能作为精确 JIT 代码堆。</summary>
    internal long AnonymousExecutableBytes { get; private set; }
    /// <summary>内存文件的可执行驻留页包含运行时双映射代码，不能等同于独占 JIT 分配。</summary>
    internal long MemoryFileExecutableBytes { get; private set; }
    /// <summary>仅累计系统明确标记的栈驻留页。</summary>
    internal long NamedStackBytes { get; private set; }
    /// <summary>文件分组到达预算时标记明细裁剪，完整类别汇总仍然保留。</summary>
    private bool _filesTruncated;

    /// <summary>将互斥映射类型的实测值加入汇总，缺少比例分摊时保持空值。</summary>
    internal void Add(string kind, string name, long resident, long privateResident, long? proportional, bool executable = false, long? virtualBytes = null)
    {
        if (!_categories.TryGetValue(kind, out var category)) _categories[kind] = category = new();
        Accumulate(category, resident, privateResident, proportional, virtualBytes);
        if (kind == "Anonymous" && executable) AnonymousExecutableBytes += resident;
        if (kind == "MemoryFile" && executable) MemoryFileExecutableBytes += resident;
        if (kind == "Stack") NamedStackBytes += resident;
        if (kind is not ("Image" or "MappedFile" or "MemoryFile") || string.IsNullOrEmpty(name)) return;
        var key = (kind, name);
        if (!_files.TryGetValue(key, out var file))
        {
            if (_files.Count >= 4096) { _filesTruncated = true; return; }
            _files[key] = file = new();
        }
        Accumulate(file, resident, privateResident, proportional, virtualBytes);
    }

    /// <summary>查询超时不提供不完整总量；用三十二项优先队列选取文件明细，不复制全部分组排序，相同驻留量保持插入顺序。</summary>
    internal ProcessMemoryBreakdown Complete(string source, bool complete, bool proportional, long? swap, bool detailedMappings)
    {
        var topFiles = new PriorityQueue<KeyValuePair<(string Kind, string Name), MappingTotals>, (long Resident, int Order)>(32);
        var order = 0;
        foreach (var file in _files)
        {
            var priority = (file.Value.ResidentBytes, -order++);
            if (topFiles.Count < 32) topFiles.Enqueue(file, priority);
            else topFiles.EnqueueDequeue(file, priority);
        }
        var files = new MemoryMappingUsage[topFiles.Count];
        for (var index = files.Length - 1; index >= 0; index--)
        {
            var file = topFiles.Dequeue();
            files[index] = new(file.Key.Kind, file.Key.Name, file.Value.ResidentBytes, file.Value.PrivateResidentBytes, file.Value.ProportionalBytes, file.Value.VirtualBytes);
        }
        return new()
        {
            Status = complete ? HealthReadStatus.Ok : HealthReadStatus.Failed,
            Source = source,
            Truncated = !complete || _filesTruncated,
            ResidentBytes = complete ? _categories.Values.Sum(item => item.ResidentBytes) : null,
            PrivateResidentBytes = complete ? _categories.Values.Sum(item => item.PrivateResidentBytes) : null,
            ProportionalBytes = complete && proportional ? _categories.Values.Sum(item => item.ProportionalBytes ?? 0) : null,
            AnonymousExecutableBytes = complete ? AnonymousExecutableBytes : null,
            MemoryFileExecutableBytes = complete && detailedMappings ? MemoryFileExecutableBytes : null,
            NamedStackBytes = complete && detailedMappings ? NamedStackBytes : null,
            SwapBytes = complete ? swap : null,
            Categories = complete ? _categories.OrderByDescending(item => item.Value.ResidentBytes)
                .Select(item => new MemoryMappingUsage(item.Key, item.Key, item.Value.ResidentBytes, item.Value.PrivateResidentBytes, item.Value.ProportionalBytes, item.Value.VirtualBytes)).ToArray() : [],
            Files = files,
            FileCount = _files.Count
        };
    }

    /// <summary>只公开文件末段；同名文件合并显示，绝对路径和地址均不进入响应。</summary>
    internal static string FileName(ReadOnlySpan<char> path)
    {
        var name = path;
        if (name.EndsWith(" (deleted)", StringComparison.Ordinal)) name = name[..^10];
        var separator = name.LastIndexOfAny('/', '\\');
        if (separator >= 0) name = name[(separator + 1)..];
        return name[..Math.Min(name.Length, 256)].ToString();
    }

    /// <summary>每个分组只创建一次累计器，缺测一旦出现便保持空值；累计器不进入响应，避免污染缓存快照。</summary>
    private static void Accumulate(MappingTotals total, long resident, long privateResident, long? proportional, long? virtualBytes)
    {
        total.ResidentBytes += resident;
        total.PrivateResidentBytes += privateResident;
        total.ProportionalBytes = total.ProportionalBytes.HasValue && proportional.HasValue ? total.ProportionalBytes.Value + proportional.Value : null;
        total.VirtualBytes = total.VirtualBytes.HasValue && virtualBytes.HasValue ? total.VirtualBytes.Value + virtualBytes.Value : null;
    }

    /// <summary>只承载当前采样四项累计值，字典使用引用以限制大分组表的元素宽度。</summary>
    private sealed class MappingTotals
    {
        /// <summary>该分组各段的驻留量之和。</summary>
        internal long ResidentBytes { get; set; }
        /// <summary>该分组各段的私有驻留量之和。</summary>
        internal long PrivateResidentBytes { get; set; }
        /// <summary>任一段缺测后保持空值。</summary>
        internal long? ProportionalBytes { get; set; } = 0;
        /// <summary>虚拟长度单独累计，任一段缺测后保持空值。</summary>
        internal long? VirtualBytes { get; set; } = 0;
    }
}
