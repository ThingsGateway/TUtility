

namespace TUtility;

/// <summary>
/// 系统信息输出
/// </summary>
public class SystemInfoOutput
{
    /// <summary>
    /// CPU使用率(%)
    /// </summary>
    public double CpuPercent { get; set; }

    /// <summary>
    /// 内存使用率(%)
    /// </summary>
    public double MemoryPercent { get; set; }

    /// <summary>
    /// 已用内存(MB)
    /// </summary>
    public ulong MemoryUsed { get; set; }

    /// <summary>
    /// 总内存(MB)
    /// </summary>
    public ulong MemoryTotal { get; set; }

    /// <summary>
    /// 运行时间
    /// </summary>
    public string Uptime { get; set; }

    /// <summary>
    /// 进程运行时间
    /// </summary>
    public string ProcessUptime { get; set; }

    /// <summary>
    /// 进程内存(MB)
    /// </summary>
    public ulong ProcessMemory { get; set; }

    /// <summary>
    /// 进程CPU使用率(%)
    /// </summary>
    public double ProcessCpuPercent { get; set; }

    /// <summary>
    /// GC内存(MB)
    /// </summary>
    public ulong GcMemory { get; set; }

    /// <summary>
    /// 上行速度，单位为字节每秒。
    /// </summary>
    public ulong UplinkSpeed { get; set; }

    /// <summary>
    /// 下行速度，单位为字节每秒。
    /// </summary>
    public ulong DownlinkSpeed { get; set; }

    /// <summary>
    /// 磁盘使用率(%)
    /// </summary>
    public double DiskPercent { get; set; }

    /// <summary>
    /// 磁盘名称
    /// </summary>
    public string? DiskName { get; set; }

    /// <summary>
    /// 磁盘已用空间(MB)
    /// </summary>
    public ulong DiskUsed { get; set; }

    /// <summary>
    /// 磁盘总空间(MB)
    /// </summary>
    public ulong DiskTotal { get; set; }

    /// <summary>
    /// 系统总磁盘空间(MB)
    /// </summary>
    public ulong SystemDiskTotal { get; set; }

    /// <summary>
    /// 系统总磁盘已用空间(MB)
    /// </summary>
    public ulong SystemDiskUsed { get; set; }
}
