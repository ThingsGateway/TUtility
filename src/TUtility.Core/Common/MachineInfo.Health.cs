using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace TUtility;

/// <summary>四类硬件诊断按需采样且所有客户端共享三十秒快照，慢查询不阻塞 GC 和资源总览。</summary>
public partial class MachineInfo
{
    /// <summary>快照只有一个缓存项，不保存硬件历史。</summary>
    private readonly ExpiringDictionary<string, SystemHealthSnapshot> _healthCache = new(30, StringComparer.Ordinal);
    /// <summary>并发客户端共用同一次异步采集。</summary>
    private readonly object _healthSync = new();
    /// <summary>服务退场会取消所属系统命令和网络检测。</summary>
    private readonly CancellationTokenSource _stopping = new();
    /// <summary>正在运行的采样只保留一份任务。</summary>
    private Task<SystemHealthSnapshot>? _healthSampling;
    /// <summary>上次采样的单调时间用于磁盘和网络差量。</summary>
    private long _healthLastTimestamp;
    /// <summary>只保留当前网卡的前一次统计，移除的网卡不残留。</summary>
    private Dictionary<string, NetworkHealth> _networks = new(StringComparer.Ordinal);
    /// <summary>上游检测最多保留十六个目标，检测结果三十秒内共享。</summary>
    private readonly Dictionary<string, Task<NetworkProbeOutput>> _probes = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>最多同时执行两个主动检测，重复请求不创建等待队列。</summary>
    private readonly SemaphoreSlim _probeSlots = new(2, 2);

    /// <summary>调用者离开不会取消其他客户端仍在等待的共享采样。</summary>
    public Task<SystemHealthSnapshot> GetHealthSnapshotAsync()
    {
        lock (_healthSync)
        {
            _stopping.Token.ThrowIfCancellationRequested();
            if (_healthSampling is { IsCompletedSuccessfully: true } && _healthCache.TryGetValue("health", out _)) return _healthSampling;
            if (_healthSampling is { IsCompleted: false }) return _healthSampling;
            return _healthSampling = SampleHealthAsync();
        }
    }

    /// <summary>系统命令有整体期限，单个来源失败保留其它来源；缓存从完成时起有效三十秒。</summary>
    private async Task<SystemHealthSnapshot> SampleHealthAsync()
    {
        await Task.Yield();
        _stopping.Token.ThrowIfCancellationRequested();
        var started = TUtility.ValueStopwatch.StartNew();
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token);
        budget.CancelAfter(TimeSpan.FromSeconds(15));
        var platform = OperatingSystem.IsLinux() ? await ReadLinuxHealthAsync(budget.Token).ConfigureAwait(false)
            : OperatingSystem.IsWindows() ? await ReadWindowsHealthAsync(budget.Token).ConfigureAwait(false)
            : new SystemHealthSnapshot { Sources = [new("platform", null, null, "", HealthReadStatus.Unsupported, Environment.OSVersion.Platform.ToString())] };
        var networkTime = Stopwatch.GetTimestamp();
        var elapsed = _healthLastTimestamp == 0 ? 0 : Stopwatch.GetElapsedTime(_healthLastTimestamp, networkTime).TotalSeconds;
        var networks = ReadNetworks(platform.Networks, elapsed);
        var snapshot = new SystemHealthSnapshot
        {
            SampledAt = DateTimeOffset.UtcNow,
            DurationMilliseconds = started.GetElapsedTime().TotalMilliseconds,
            Identity = platform.Identity,
            Cpus = platform.Cpus,
            Memory = platform.Memory,
            Sensors = platform.Sensors,
            Networks = networks,
            Interfaces = platform.Interfaces,
            Disks = platform.Disks,
            Volumes = OperatingSystem.IsLinux() ? platform.Volumes : ReadWindowsVolumes(),
            Sources = platform.Sources
        };
        _healthLastTimestamp = networkTime;
        lock (_healthSync)
        {
            if (!_stopping.IsCancellationRequested) _healthCache.Set("health", snapshot);
        }
        return snapshot;
    }

    /// <summary>按网络配置规则筛选有 IP 地址的网卡后计算累计字节差量，首次读取或计数回退时保留缺测。</summary>
    private NetworkHealth[] ReadNetworks(NetworkHealth[] platform, double elapsed)
    {
        var result = new List<NetworkHealth>();
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (result.Count == 128) break;
            if (!NetworkInterfaceFilter.IsRelevant(adapter.NetworkInterfaceType, adapter.OperationalStatus, adapter.Name, adapter.Description)) continue;
            try
            {
                var ip = adapter.GetIPProperties();
                if (!ip.UnicastAddresses.Any(address => address.Address.AddressFamily is AddressFamily.InterNetwork or AddressFamily.InterNetworkV6)) continue;
                var stats = adapter.GetIPStatistics();
                var detail = platform.FirstOrDefault(row => row.Id.Trim('{', '}').Equals(adapter.Id.Trim('{', '}'), StringComparison.OrdinalIgnoreCase));
                var duplex = OperatingSystem.IsLinux() ? ReadFile($"/sys/class/net/{adapter.Name}/duplex") : detail?.Duplex;
                var down = OperatingSystem.IsLinux() ? ParseNumber(ReadFile($"/sys/class/net/{adapter.Name}/carrier_down_count")) : detail?.LinkDownCount;
                _networks.TryGetValue(adapter.Id, out var previous);
                var receiveRate = elapsed > 0 && previous?.ReceivedBytes is long received && stats.BytesReceived >= received ? (stats.BytesReceived - received) / elapsed : (double?)null;
                var sendRate = elapsed > 0 && previous?.SentBytes is long sent && stats.BytesSent >= sent ? (stats.BytesSent - sent) / elapsed : (double?)null;
                result.Add(new(adapter.Id, adapter.Name, adapter.Description, adapter.NetworkInterfaceType.ToString(), adapter.OperationalStatus.ToString(), adapter.GetPhysicalAddress().ToString(),
                    ip.UnicastAddresses.Take(32).Select(address => $"{address.Address}/{address.PrefixLength}").ToArray(),
                    ip.GatewayAddresses.Take(16).Select(address => address.Address.ToString()).ToArray(), ip.DnsAddresses.Take(16).Select(address => address.ToString()).ToArray(),
                    adapter.Speed > 0 ? adapter.Speed : detail?.SpeedBits, duplex, stats.BytesReceived, stats.BytesSent, receiveRate, sendRate,
                    stats.IncomingPacketsWithErrors, stats.OutgoingPacketsWithErrors, stats.IncomingPacketsDiscarded, OperatingSystem.IsMacOS() ? null : stats.OutgoingPacketsDiscarded,
                    down.HasValue ? (long)down.Value : null, HealthReadStatus.Ok));
            }
            catch (Exception exception) when (exception is NetworkInformationException or PlatformNotSupportedException or ObjectDisposedException)
            {
                result.Add(new(adapter.Id, adapter.Name, adapter.Description, adapter.NetworkInterfaceType.ToString(), "Unknown", "", [], [], [], null, null, null, null, null, null, null, null, null, null, null, HealthReadStatus.Failed));
            }
        }
        _networks = result.ToDictionary(row => row.Id, StringComparer.Ordinal);
        return result.ToArray();
    }

    /// <summary>Windows 卷容量只读查询；不可访问卷仍保留名称与明确状态。</summary>
    private static VolumeHealth[] ReadWindowsVolumes()
    {
        var result = new List<VolumeHealth>();
        foreach (var drive in DriveInfo.GetDrives().Where(item => item.DriveType is DriveType.Fixed or DriveType.Removable).Take(128))
        {
            try { if (drive.IsReady) result.Add(new(drive.Name, drive.DriveFormat, drive.TotalSize, drive.AvailableFreeSpace, null, null, HealthReadStatus.Ok)); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { result.Add(new(drive.Name, "", null, null, null, null, exception is UnauthorizedAccessException ? HealthReadStatus.Denied : HealthReadStatus.Failed)); }
        }
        return result.ToArray();
    }

    /// <summary>显式上游检测按目标合并并发，保留有限的观察计数；不创建后台探测。</summary>
    public async Task<NetworkProbeOutput> ProbeNetworkAsync(NetworkProbeInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var host = input.Host?.Trim() ?? "";
        var port = input.Port;
        if (host.Length is 0 or > 253 || Uri.CheckHostName(host) == UriHostNameType.Unknown || input.Port is < 1 or > 65535)
            throw new ArgumentException("Provide a valid hostname or IP address and a TCP port between 1 and 65535.");
        if (IPAddress.TryParse(host, out var address)) host = address.ToString();
        var key = $"{host}:{port}";
        Task<NetworkProbeOutput> operation;
        while (true)
        {
            Task<NetworkProbeOutput>? previousTask;
            lock (_healthSync)
            {
                _stopping.Token.ThrowIfCancellationRequested();
                _probes.TryGetValue(key, out previousTask);
                if (previousTask is { IsCompleted: false }) { operation = previousTask; break; }
            }
            var last = previousTask?.IsCompletedSuccessfully == true ? await previousTask.ConfigureAwait(false) : null;
            lock (_healthSync)
            {
                _stopping.Token.ThrowIfCancellationRequested();
                _probes.TryGetValue(key, out var current);
                if (current != previousTask) continue;
                if (last != null && (DateTimeOffset.UtcNow - last.SampledAt).TotalSeconds < 30) { operation = previousTask!; break; }
                if (previousTask == null && _probes.Count >= 16)
                {
                    var retired = _probes.FirstOrDefault(pair => pair.Value.IsCompleted);
                    if (retired.Key == null) throw new InvalidOperationException("Network diagnostic capacity is busy. Try again later.");
                    _probes.Remove(retired.Key);
                }
                operation = _probes[key] = ProbeCoreAsync(host, port, last);
                break;
            }
        }
        return await operation.ConfigureAwait(false);
    }

    /// <summary>连接与 ICMP 使用各自超时，失败不会建立无限重试；ICMP 被禁用不冒充 TCP 断连。</summary>
    private async Task<NetworkProbeOutput> ProbeCoreAsync(string host, int port, NetworkProbeOutput? previous)
    {
        await Task.Yield();
        if (!await _probeSlots.WaitAsync(0, _stopping.Token).ConfigureAwait(false)) throw new InvalidOperationException("Network diagnostics are busy. Try again later.");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            var started = TUtility.ValueStopwatch.StartNew();
            double? connect = null;
            string? error = null;
            using var client = new TcpClient();
            try { await client.ConnectAsync(host, port, timeout.Token).ConfigureAwait(false); connect = started.GetElapsedTime().TotalMilliseconds; }
            catch (SocketException exception) { error = exception.SocketErrorCode.ToString(); }
            catch (OperationCanceledException) when (!_stopping.IsCancellationRequested) { error = "Timeout"; }
            double? roundTrip = null;
            try
            {
                using var ping = new Ping();
                var reply = await ping.SendPingAsync(host, TimeSpan.FromSeconds(1), cancellationToken: _stopping.Token).ConfigureAwait(false);
                if (reply.Status == IPStatus.Success) roundTrip = reply.RoundtripTime;
            }
            catch (Exception exception) when (exception is PingException or SocketException or OperationCanceledException or PlatformNotSupportedException) { }
            return new(host, port, DateTimeOffset.UtcNow, connect.HasValue, connect, roundTrip,
                (previous?.ObservedDisconnects ?? 0) + (previous?.Connected == true && !connect.HasValue ? 1 : 0), (previous?.Samples ?? 0) + 1, error);
        }
        finally { _probeSlots.Release(); }
    }

    /// <summary>撤下当前共享实例，取消所属查询，清除快照并释放原生计数器。旧实例重复释放不影响新实例。</summary>
    public void Dispose()
    {
        Interlocked.CompareExchange(ref _current, null, this);
        lock (_healthSync)
        {
            if (_stopping.IsCancellationRequested) return;
            _stopping.Cancel();
            _healthCache.Dispose();
            _healthSampling = null;
            _probes.Clear();
        }
        lock (_sampleSync)
        {
            _runtimeCache.Dispose();
            _systemInfo = null;
            _observed.Clear();
            _observedSnapshot = [];
        }
        lock (_memorySync)
        {
            _memoryCache.Dispose();
        }
        DisposeWindowsHealth();
        GC.SuppressFinalize(this);
    }
}
