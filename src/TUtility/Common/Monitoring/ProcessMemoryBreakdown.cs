namespace TUtility;

/// <summary>按映射汇总驻留页，共享页的比例分摊值仅在系统提供时填写。</summary>
public sealed class ProcessMemoryBreakdown
{
    /// <summary>权限不足或查询失败时保留缺测状态。</summary>
    public HealthReadStatus Status { get; init; } = HealthReadStatus.Unsupported;
    /// <summary>实际使用的操作系统只读接口。</summary>
    public string Source { get; init; } = string.Empty;
    /// <summary>查询受数量或时间预算限制时不发布不完整的总量。</summary>
    public bool Truncated { get; init; }
    /// <summary>映射查询报告的物理驻留页总量。</summary>
    public long? ResidentBytes { get; init; }
    /// <summary>驻留共享页按共享进程数分摊后的总量。</summary>
    public long? ProportionalBytes { get; init; }
    /// <summary>私有驻留页总量，与进程私有提交量不同。</summary>
    public long? PrivateResidentBytes { get; init; }
    /// <summary>匿名可执行驻留页包含 JIT、运行时桩和其他动态代码，不能独立归因于 JIT。</summary>
    public long? AnonymousExecutableBytes { get; init; }
    /// <summary>内存文件可执行映射的驻留量，包含运行时双映射代码，共享页面仍可能有其他别名。</summary>
    public long? MemoryFileExecutableBytes { get; init; }
    /// <summary>系统明确标记为栈的驻留页，不包含无法标记的线程栈。</summary>
    public long? NamedStackBytes { get; init; }
    /// <summary>已换出的映射字节，不包含在驻留量中。</summary>
    public long? SwapBytes { get; init; }
    /// <summary>所有映射的类别汇总，不受明细表数量限制。</summary>
    public MemoryMappingUsage[] Categories { get; init; } = [];
    /// <summary>最多显示驻留量最高的三十二个文件，路径仅保留文件名。</summary>
    public MemoryMappingUsage[] Files { get; init; } = [];
    /// <summary>已统计的文件名类别分组数，最多四千零九十六项。</summary>
    public int FileCount { get; init; }
}

/// <summary>映射类别或文件的驻留统计；文件不暴露部署绝对路径。</summary>
public sealed record MemoryMappingUsage(string Kind, string Name, long ResidentBytes, long PrivateResidentBytes, long? ProportionalBytes, long? VirtualBytes);
