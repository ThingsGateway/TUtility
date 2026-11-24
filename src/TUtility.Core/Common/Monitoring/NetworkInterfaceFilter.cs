using System.Net.NetworkInformation;

namespace TUtility;

/// <summary>网络配置与系统监控共用接口筛选，排除虚拟设备及不可用的接口类型和状态。</summary>
public static class NetworkInterfaceFilter
{
    /// <summary>按系统接口名称和描述识别虚拟化、隧道及蓝牙设备，避免每块网卡重复分配关键词。</summary>
    private static readonly string[] ExcludedKeywords = ["virtual", "vmware", "virtualbox", "hyper-v", "veth", "docker", "vnic", "tunnel", "loopback", "isatap", "teredo", "6to4", "wan miniport", "bluetooth", "wireless pan"];

    /// <summary>仅保留 Up 或 Down 的常规网卡；名称和描述采用忽略大小写的包含匹配。</summary>
    public static bool IsRelevant(NetworkInterfaceType type, OperationalStatus status, string? name, string? description)
    {
        if (type is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel or NetworkInterfaceType.Ppp
            || status > OperationalStatus.Down) return false;
        foreach (var keyword in ExcludedKeywords)
            if (name?.Contains(keyword, StringComparison.OrdinalIgnoreCase) == true
                || description?.Contains(keyword, StringComparison.OrdinalIgnoreCase) == true) return false;
        return true;
    }
}
