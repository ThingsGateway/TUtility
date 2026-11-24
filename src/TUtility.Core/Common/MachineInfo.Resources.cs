using System.ComponentModel;
using System.Diagnostics;

namespace TUtility;

public partial class MachineInfo
{
    /// <summary>内存总量。单位MB</summary>
    [DisplayName("内存总量")]
    public UInt64 Memory { get; set; }

    /// <summary>可用内存。单位MB</summary>
    [DisplayName("可用内存")]
    public UInt64 AvailableMemory { get; set; }

    /// <summary>CPU占用率</summary>
    [DisplayName("CPU占用率")]
    public Double CpuRate { get; set; }

    /// <summary>网络上行速度。字节每秒，初始化后首次读取为0</summary>
    [DisplayName("网络上行速度")]
    public UInt64 UplinkSpeed { get; set; }

    /// <summary>网络下行速度。字节每秒，初始化后首次读取为0</summary>
    [DisplayName("网络下行速度")]
    public UInt64 DownlinkSpeed { get; set; }

    /// <summary>温度。单位度</summary>
    [DisplayName("温度")]
    public Double Temperature { get; set; }

    /// <summary>电池剩余。小于1的小数，常用百分比表示</summary>
    [DisplayName("电池剩余")]
    public Double Battery { get; set; }

    /// <summary>显式刷新更新共享运行时快照；普通客户端读取由三十秒缓存合并。</summary>
    public void Refresh()
    {
        lock (_sampleSync)
        {
            _stopping.Token.ThrowIfCancellationRequested();
            _systemInfo = null;
            _runtimeCache.Set("runtime", SampleRuntime());
        }
    }

    /// <summary>复用当前采样的进程与回收器读数，容量属性统一换算为 MiB。</summary>
    private void RefreshMemoryInfo(Process process, GCMemoryInfo info, double? cpuPercent)
    {
        ProcessCpuRate = (cpuPercent ?? 0) / 100;
        HighMemoryLoadThreshold = (ulong)(info.HighMemoryLoadThresholdBytes / 1024 / 1024);
        TotalAvailableMemory = (ulong)(info.TotalAvailableMemoryBytes / 1024 / 1024);
        HeapSize = (ulong)(info.HeapSizeBytes / 1024 / 1024);
        TotalMemory = (ulong)(GC.GetTotalMemory(false) / 1024 / 1024);
        FragmentedBytes = (ulong)(info.FragmentedBytes / 1024 / 1024);
        GCAvailableMemory = (ulong)Math.Max(0, (info.TotalAvailableMemoryBytes - info.MemoryLoadBytes) / 1024 / 1024);
        CommittedBytes = (ulong)(info.TotalCommittedBytes / 1024 / 1024);
        TotalAllocatedBytes = (ulong)(GC.GetTotalAllocatedBytes(false) / 1024 / 1024);
        TotalPauseDurationMs = (ulong)GC.GetTotalPauseDuration().TotalMilliseconds;
        GcGen0Count = GC.CollectionCount(0);
        GcGen1Count = GC.CollectionCount(1);
        GcGen2Count = GC.CollectionCount(2);
        IsServerGC = System.Runtime.GCSettings.IsServerGC;
        GCLatencyMode = System.Runtime.GCSettings.LatencyMode;
        PinnedObjectsCount = info.PinnedObjectsCount;
        FinalizationPendingCount = info.FinalizationPendingCount;
        VirtualMemory = (ulong)(process.VirtualMemorySize64 / 1024 / 1024);
        PrivateMemory = (ulong)(process.PrivateMemorySize64 / 1024 / 1024);
        PeakWorkingSet = (ulong)(process.PeakWorkingSet64 / 1024 / 1024);
        WorkingSet = (ulong)(process.WorkingSet64 / 1024 / 1024);
    }

    /// <summary>资源概览只读取内核计数器和小型统计文件，传感器命令由独立硬件诊断负责。</summary>
    private void RefreshHostResources()
    {
        if (OperatingSystem.IsWindows())
        {
            var memory = new MemoryStatus { Length = (uint)System.Runtime.InteropServices.Marshal.SizeOf<MemoryStatus>() };
            if (GlobalMemoryStatusEx(ref memory))
            {
                Memory = memory.TotalPhysical / 1024 / 1024;
                AvailableMemory = Math.Min(memory.TotalPhysical, memory.AvailablePhysical) / 1024 / 1024;
            }
            if (GetSystemTimes(out var idle, out var kernel, out var user))
                UpdateCpuRate(idle.ToLong(), kernel.ToLong() + user.ToLong());
            var battery = new PowerStatus().BatteryLifePercent;
            Battery = battery >= 0 ? battery : 0;
        }
        else if (OperatingSystem.IsLinux())
        {
            using (var reader = File.OpenText("/proc/meminfo"))
            {
                var memory = ReadValues(reader, true);
                var container = ReadContainerMemory();
                var effective = GetEffectiveMemory(memory.GetValueOrDefault("MemTotal"), memory.GetValueOrDefault("MemAvailable"), container.LimitBytes, container.UsageBytes);
                Memory = effective.Total / 1024 / 1024;
                AvailableMemory = effective.Available / 1024 / 1024;
            }
            using (var reader = File.OpenText("/proc/stat"))
            {
                if (reader.ReadLine() is { } line && ParseCpuTime(line.AsSpan()) is { } cpu)
                    UpdateCpuRate(cpu.Idle, cpu.Total);
            }
            var temperature = ParseNumber(ReadFile("/sys/class/thermal/thermal_zone0/temp"));
            if (temperature.HasValue) Temperature = temperature.Value / 1000;
            var battery = ParseNumber(ReadFile("/sys/class/power_supply/BAT0/capacity"));
            if (battery.HasValue) Battery = Math.Clamp(battery.Value / 100, 0, 1);
        }
    }

    /// <summary>容器限额和主机物理容量取有效上限，超限与零使用都不会引发无符号下溢。</summary>
    internal static (ulong Total, ulong Available) GetEffectiveMemory(long? hostTotal, long? hostAvailable, long? limit, long? usage)
    {
        var total = Math.Max(0, hostTotal ?? 0);
        var available = Math.Clamp(hostAvailable ?? 0, 0, total);
        if (limit is > 0 && usage is >= 0)
        {
            total = total > 0 ? Math.Min(total, limit.Value) : limit.Value;
            available = Math.Min(available, Math.Max(0, limit.Value - usage.Value));
        }
        return ((ulong)total, (ulong)Math.Min(total, available));
    }

    /// <summary>两次有效累计计数计算主机负载，首次读取与计数回退只建立基线。</summary>
    private void UpdateCpuRate(long idle, long total)
    {
        var previous = _systemTime;
        _systemTime = (idle, total);
        CpuRate = previous.HasValue && total > previous.Value.TotalTime && idle >= previous.Value.IdleTime
            ? Math.Clamp(1d - (double)(idle - previous.Value.IdleTime) / (total - previous.Value.TotalTime), 0, 1) : 0;
    }

    /// <summary>只累计前八项处理器时间，空闲包含等待输入输出，访客时间不重复计入。</summary>
    internal static (long Total, long Idle)? ParseCpuTime(ReadOnlySpan<char> line)
    {
        Span<Range> fields = stackalloc Range[12];
        var count = line.Split(fields, ' ', StringSplitOptions.RemoveEmptyEntries);
        if (count < 5 || line[fields[0]] is not "cpu") return null;
        long total = 0, idle = 0;
        for (var index = 1; index < Math.Min(count, 9); index++)
        {
            if (!long.TryParse(line[fields[index]], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var value)
                || value > long.MaxValue - total) return null;
            total += value;
            if (index is 4 or 5) idle += value;
        }
        return (total, idle);
    }

    /// <summary>前一网络采样的单调时钟与累计流量，不保存明细历史。</summary>
    private long _lastTime, _lastSent, _lastReceived;

    /// <summary>显式刷新网络速率，与资源采样共用差量状态和同步边界。</summary>
    public void RefreshSpeed()
    {
        lock (_sampleSync)
        {
            _stopping.Token.ThrowIfCancellationRequested();
            RefreshSpeedCore();
        }
    }

    /// <summary>网络计数重置后重新建立基线，不能继续显示上一个区间的速率。</summary>
    private void RefreshSpeedCore()
    {
        long sent = 0, received = 0;
        try
        {
            foreach (var adapter in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
            {
                try
                {
                    var statistics = adapter.GetIPStatistics();
                    sent += statistics.BytesSent;
                    received += statistics.BytesReceived;
                }
                catch (System.Net.NetworkInformation.NetworkInformationException) { }
            }
        }
        catch (System.Net.NetworkInformation.NetworkInformationException) { }
        var now = Stopwatch.GetTimestamp();
        var elapsed = _lastTime == 0 ? 0 : Stopwatch.GetElapsedTime(_lastTime, now).TotalSeconds;
        UplinkSpeed = elapsed > 0 && sent >= _lastSent ? (ulong)((sent - _lastSent) / elapsed) : 0;
        DownlinkSpeed = elapsed > 0 && received >= _lastReceived ? (ulong)((received - _lastReceived) / elapsed) : 0;
        _lastSent = sent;
        _lastReceived = received;
        _lastTime = now;
    }
}
