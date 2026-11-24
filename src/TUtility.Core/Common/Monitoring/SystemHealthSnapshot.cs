using System.Text.Json.Serialization;

namespace TUtility;

/// <summary>区分未提供、权限不足、读取失败和首次采样，避免把缺失数据显示为零。</summary>
[JsonConverter(typeof(JsonStringEnumConverter<HealthReadStatus>))]
public enum HealthReadStatus
{
    /// <summary>读取成功。</summary>
    Ok,
    /// <summary>系统或设备未提供。</summary>
    Unsupported,
    /// <summary>当前身份无读取权限。</summary>
    Denied,
    /// <summary>读取出错或达到查询期限。</summary>
    Failed,
    /// <summary>区间指标尚需下一次累计计数。</summary>
    WarmingUp
}

/// <summary>硬件传感器采用原始数值和单位，标签与状态由界面本地化。</summary>
public sealed record HealthMetric(string Key, string? Text, double? Value, string Unit, HealthReadStatus Status, string Source);

/// <summary>单个逻辑处理器的区间负载与当前频率；降频计数仅来自硬件热限制计数器。</summary>
public sealed record CpuHealth(string Name, double? LoadPercent, double? FrequencyMHz, double? MaximumMHz, long? ThermalThrottleCount,
    double? TemperatureCelsius = null, double? FrequencyLimitMHz = null, long? ThermalThrottleDelta = null);

/// <summary>按网卡提供地址、链路及自系统计数器启动以来的错误总量。</summary>
public sealed record NetworkHealth(string Id, string Name, string Description, string Kind, string State, string Mac,
    string[] Addresses, string[] Gateways, string[] Dns, long? SpeedBits, string? Duplex,
    long? ReceivedBytes, long? SentBytes, double? ReceiveBytesPerSecond, double? SendBytesPerSecond,
    long? ReceiveErrors, long? SendErrors, long? ReceiveDrops, long? SendDrops, long? LinkDownCount, HealthReadStatus Status);

/// <summary>USB、CAN 仅枚举驱动绑定与系统报告的实际参数，不打开设备或读取现场报文。</summary>
public sealed record FieldInterfaceHealth(string Id, string Kind, string Name, string? Owner, string? State, string? Parameters, HealthReadStatus Status, string? Location = null);

/// <summary>块设备的区间吞吐与延迟；寿命和磨损来自设备原生健康数据。</summary>
public sealed record DiskHealth(string Name, string? Model, double? ReadBytesPerSecond, double? WriteBytesPerSecond,
    double? ReadIops, double? WriteIops, double? ReadLatencyMs, double? WriteLatencyMs, double? BusyPercent,
    HealthMetric[] Health, HealthReadStatus Status);

/// <summary>文件系统容量与 inode 使用量；Windows 文件系统不伪造 inode 数值。</summary>
public sealed record VolumeHealth(string Mount, string FileSystem, long? TotalBytes, long? AvailableBytes,
    ulong? TotalInodes, ulong? FreeInodes, HealthReadStatus Status);

/// <summary>四类整机诊断的一份共享快照，不包含日志、报文、密码或无限历史。</summary>
public sealed class SystemHealthSnapshot
{
    /// <summary>共享采样完成时间。</summary>
    public DateTimeOffset SampledAt { get; init; }
    /// <summary>本次真实采集耗时，缓存命中不重复采集。</summary>
    public double DurationMilliseconds { get; init; }
    /// <summary>硬件和固件身份在进程内只采集一次。</summary>
    public HealthMetric[] Identity { get; init; } = [];
    /// <summary>内存压力和交换空间。</summary>
    public HealthMetric[] Memory { get; init; } = [];
    /// <summary>温度、风扇、电源、电池与蜂窝模块状态。</summary>
    public HealthMetric[] Sensors { get; init; } = [];
    /// <summary>逻辑处理器最多一千零二十四项。</summary>
    public CpuHealth[] Cpus { get; init; } = [];
    /// <summary>当前网卡，最多一百二十八项。</summary>
    public NetworkHealth[] Networks { get; init; } = [];
    /// <summary>USB 和 CAN 接口，最多五百一十二项，不包含串口诊断。</summary>
    public FieldInterfaceHealth[] Interfaces { get; init; } = [];
    /// <summary>物理块设备，最多一百二十八项。</summary>
    public DiskHealth[] Disks { get; init; } = [];
    /// <summary>本地文件系统挂载点，最多一百二十八项。</summary>
    public VolumeHealth[] Volumes { get; init; } = [];
    /// <summary>各采集来源的结构化状态，不返回原始异常和系统命令输出。</summary>
    public HealthMetric[] Sources { get; init; } = [];
}
