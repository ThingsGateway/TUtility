namespace TUtility;

/// <summary>只检测显式指定的 TCP 上游，不接受命令、URL 或路径。</summary>
public sealed class NetworkProbeInput
{
    /// <summary>DNS 主机名或 IPv4、IPv6 地址。</summary>
    public string Host { get; set; } = string.Empty;
    /// <summary>目标 TCP 端口。</summary>
    public int Port { get; set; }
}

/// <summary>检测记录的断连次数只统计相邻成功检测后的失败转换，不冒充连接事件总数。</summary>
public sealed record NetworkProbeOutput(string Host, int Port, DateTimeOffset SampledAt, bool Connected,
    double? ConnectMilliseconds, double? RoundTripMilliseconds, long ObservedDisconnects, long Samples, string? Error);
