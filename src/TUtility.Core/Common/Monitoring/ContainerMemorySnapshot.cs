namespace TUtility;

/// <summary>控制组匿名、文件和内核统计存在包含关系，不能直接累加。</summary>
public sealed class ContainerMemorySnapshot
{
    /// <summary>未挂载内存控制器和无读取权限与正常零值分别表示。</summary>
    public HealthReadStatus Status { get; init; } = HealthReadStatus.Unsupported;
    /// <summary>内核实际提供的控制器版本。</summary>
    public string Version { get; init; } = string.Empty;
    /// <summary>当前控制组计费总量，包括组内其他进程及文件缓存。</summary>
    public long? UsageBytes { get; init; }
    /// <summary>有限的内存上限；未设置上限由独立状态说明。</summary>
    public long? LimitBytes { get; init; }
    /// <summary>明确读取到无限制设置，而非读取失败。</summary>
    public bool LimitUnlimited { get; init; }
    /// <summary>保留系统原始字段和单位，子项不重复计入总量。</summary>
    public HealthMetric[] Metrics { get; init; } = [];
}
