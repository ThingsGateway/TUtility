using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace TUtility;

/// <summary>在一个有期限的系统查询中读取 Windows CIM；无管理员权限的源独立返回状态。</summary>
public partial class MachineInfo
{
    /// <summary>设备身份只查询一次，不因客户端刷新重复执行固件扫描。</summary>
    private HealthMetric[]? _windowsIdentity;
    /// <summary>每核累计时间仅保留前一份，CPU 负载不依赖性能计数器是否注册。</summary>
    private ProcessorTime[]? _windowsCpu;
    /// <summary>固定数量的原生磁盘计数器复用查询，不重复启动性能查询进程。</summary>
    private PdhQueryHandle? _diskQuery;
    /// <summary>固定七种磁盘指标，仅保留系统计数器句柄。</summary>
    private readonly Dictionary<string, IntPtr> _diskCounters = new(StringComparer.Ordinal);
    /// <summary>退场释放与同步原生查询不能交叠。</summary>
    private readonly object _nativeSync = new();
    /// <summary>系统查询输出采用固定驼峰字段名，独立选项不改变应用其余 JSON 契约。</summary>
    private static readonly MachineInfoJsonSerializerContext QueryJson = new(new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });

    /// <summary>固定脚本不接收用户字符串，UTF-8 JSON 采用源生成契约反序列化。</summary>
    internal async Task<SystemHealthSnapshot> ReadWindowsHealthAsync(CancellationToken token)
    {
        var diskIo = ReadDiskIo();
        var interfaces = ReadUsbInterfaces();
        var script = "$identityRequested=" + (_windowsIdentity == null ? "$true" : "$false") + ";" + QueryScript;
        var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
        var result = await ReadHealthCommandAsync(executable, ["-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script))], token).ConfigureAwait(false);
        if (result.Output != null)
        {
            try
            {
                var data = JsonSerializer.Deserialize(result.Output, QueryJson.SystemHealthSnapshot);
                if (data != null)
                {
                    if (_windowsIdentity == null && data.Identity.Length > 0) _windowsIdentity = data.Identity;
                    return new SystemHealthSnapshot
                    {
                        Identity = _windowsIdentity ?? [],
                        Memory = ReadWindowsMemoryHealth(),
                        Cpus = ReadWindowsCpus(),
                        Sensors = data.Sensors,
                        Interfaces = interfaces,
                        Disks = MergeDiskHealth(diskIo, data.Disks),
                        Networks = data.Networks,
                        Sources = [.. data.Sources, new("windowsDiskIo", null, null, "", diskIo.Any(disk => disk.Status == HealthReadStatus.Ok) ? HealthReadStatus.Ok : diskIo.Length > 0 ? HealthReadStatus.WarmingUp : HealthReadStatus.Unsupported, "PDH PhysicalDisk")]
                    };
                }
            }
            catch (JsonException) { }
        }
        return new SystemHealthSnapshot { Identity = _windowsIdentity ?? [], Cpus = ReadWindowsCpus(), Memory = ReadWindowsMemoryHealth(), Interfaces = interfaces, Disks = diskIo, Sources = [new("windowsCim", null, null, "", result.Status == HealthReadStatus.Ok ? HealthReadStatus.Failed : result.Status, "Windows CIM")] };
    }

    /// <summary>模型和设备健康按物理磁盘编号关联；性能实例名中的卷名不作为设备身份。</summary>
    private static DiskHealth[] MergeDiskHealth(DiskHealth[] io, DiskHealth[] health)
    {
        foreach (var disk in health)
        {
            var index = Array.FindIndex(io, row => row.Name.Split(' ')[0] == disk.Name);
            if (index >= 0) io[index] = io[index] with { Model = disk.Model, Health = disk.Health };
        }
        return io.Length > 0 ? io : health;
    }

    /// <summary>PDH 负责区间差量和平均服务时间，无需每十秒启动 WMI 磁盘性能查询。</summary>
    private DiskHealth[] ReadDiskIo()
    {
        lock (_nativeSync)
        {
            _stopping.Token.ThrowIfCancellationRequested();
            if (_diskQuery == null)
            {
                if (PdhOpenQuery(null, UIntPtr.Zero, out var query) != 0) { query?.Dispose(); return []; }
                _diskQuery = query;
                foreach (var (key, counter) in new[] { ("read", "Disk Read Bytes/sec"), ("write", "Disk Write Bytes/sec"), ("readIops", "Disk Reads/sec"), ("writeIops", "Disk Writes/sec"), ("readLatency", "Avg. Disk sec/Read"), ("writeLatency", "Avg. Disk sec/Write"), ("idle", "% Idle Time") })
                    if (PdhAddEnglishCounter(query, $"\\PhysicalDisk(*)\\{counter}", UIntPtr.Zero, out var handle) == 0) _diskCounters[key] = handle;
            }
            if (_diskQuery.IsClosed || PdhCollectQueryData(_diskQuery) != 0) return [];
            var rows = new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
            foreach (var (key, counter) in _diskCounters)
            {
                uint size = 0, count = 0;
                var sizing = PdhGetFormattedCounterArray(counter, 0x8200, ref size, ref count, IntPtr.Zero);
                if ((sizing != 0 && sizing != 0x800007d2) || size is 0 or > 1024 * 1024) continue;
                var buffer = Marshal.AllocHGlobal((int)size);
                try
                {
                    if (PdhGetFormattedCounterArray(counter, 0x8200, ref size, ref count, buffer) != 0) continue;
                    for (var index = 0; index < Math.Min(count, 128); index++)
                    {
                        var item = Marshal.PtrToStructure<PdhItem>(buffer + index * Marshal.SizeOf<PdhItem>());
                        var name = Marshal.PtrToStringUni(item.Name);
                        if (name == null || name == "_Total") continue;
                        if (!rows.TryGetValue(name, out var values)) rows[name] = values = new(StringComparer.Ordinal);
                        if (item.Value.Status <= 1 && double.IsFinite(item.Value.Value)) values[key] = item.Value.Value;
                    }
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
            return rows.Select(pair => new DiskHealth(pair.Key, null, Value(pair.Value, "read"), Value(pair.Value, "write"), Value(pair.Value, "readIops"), Value(pair.Value, "writeIops"),
                Value(pair.Value, "readIops") > 0 ? Value(pair.Value, "readLatency") * 1000 : null, Value(pair.Value, "writeIops") > 0 ? Value(pair.Value, "writeLatency") * 1000 : null,
                Value(pair.Value, "idle") is double idle ? Math.Clamp(100 - idle, 0, 100) : null, [], pair.Value.Count > 0 ? HealthReadStatus.Ok : HealthReadStatus.WarmingUp)).ToArray();
        }
    }

    /// <summary>性能计数器无有效数据时保持缺测，不把未预热的零值显示为正常读数。</summary>
    private static double? Value(Dictionary<string, double> data, string key) => data.TryGetValue(key, out var value) ? Math.Max(0, value) : null;

    /// <summary>即插即用接口直接从配置管理器枚举 USB 当前设备与绑定服务，不为占用探测打开硬件句柄。</summary>
    private static FieldInterfaceHealth[] ReadUsbInterfaces()
    {
        if (GetDeviceIdListSize(out var size, "USB", 0x101) != 0 || size is 0 or > 524288) return [];
        var buffer = new char[size];
        if (GetDeviceIdList("USB", buffer, size, 0x101) != 0) return [];
        var result = new List<FieldInterfaceHealth>();
        foreach (var id in new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries).Take(128))
        {
            if (LocateDeviceNode(out var node, id, 0) != 0) continue;
            var readStatus = GetDeviceNodeStatus(out var status, out _, node, 0);
            result.Add(new(id, "USB", DeviceProperty(node, 0x0d) ?? DeviceProperty(node, 1) ?? id,
                DeviceProperty(node, 5), readStatus == 0 ? (status & 8) != 0 ? "Up" : "Down" : null, null,
                readStatus == 0 ? HealthReadStatus.Ok : HealthReadStatus.Failed, DeviceProperty(node, 0x0e)));
        }
        return result.ToArray();
    }

    /// <summary>设备注册属性限制四 KiB；未提供的通信参数或绑定信息不使用估算值。</summary>
    private static string? DeviceProperty(uint node, uint property)
    {
        var buffer = new byte[4096];
        uint length = (uint)buffer.Length;
        return GetDeviceProperty(node, property, out _, buffer, ref length, 0) == 0 && length > 1
            ? Encoding.Unicode.GetString(buffer, 0, (int)Math.Min(length, buffer.Length)).TrimEnd('\0') : null;
    }

    /// <summary>只释放本实例拥有的原生磁盘查询，不触及其他客户端或系统计数器。</summary>
    private void DisposeWindowsHealth() { lock (_nativeSync) _diskQuery?.Dispose(); }

    /// <summary>PDH 双精度值包含独立的有效性状态。</summary>
    [StructLayout(LayoutKind.Explicit)]
    private struct PdhValue
    {
        /// <summary>零和一分别代表有效数据和新数据。</summary>
        [FieldOffset(0)] public uint Status;
        /// <summary>计数器格式化后的双精度值。</summary>
        [FieldOffset(8)] public double Value;
    }
    /// <summary>通配符性能实例的名称与读数。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct PdhItem
    {
        /// <summary>名称借用本次原生缓冲区。</summary>
        public IntPtr Name;
        /// <summary>状态和值在缓冲区释放前复制。</summary>
        public PdhValue Value;
    }
    /// <summary>创建只读性能查询。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("pdh.dll", EntryPoint = "PdhOpenQueryW", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? source, UIntPtr userData, out PdhQueryHandle query);
    /// <summary>英文计数器名称不依赖 Windows 显示语言。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("pdh.dll", EntryPoint = "PdhAddEnglishCounterW", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddEnglishCounter(PdhQueryHandle query, string path, UIntPtr userData, out IntPtr counter);
    /// <summary>采集固定查询中的全部磁盘计数器。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(PdhQueryHandle query);
    /// <summary>读取通配符计数器数组，两阶段调用控制缓冲区上限。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW")]
    private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref uint size, ref uint count, IntPtr buffer);
    /// <summary>查询当前 USB 设备标识所需的字符数。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_List_SizeW", CharSet = CharSet.Unicode)]
    private static extern uint GetDeviceIdListSize(out uint size, string filter, uint flags);
    /// <summary>读取当前 USB 标识的双空字符结尾列表。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_ListW", CharSet = CharSet.Unicode)]
    private static extern uint GetDeviceIdList(string filter, [Out] char[] buffer, uint length, uint flags);
    /// <summary>定位已存在的设备节点，不创建设备或启动驱动。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Locate_DevNodeW", CharSet = CharSet.Unicode)]
    private static extern uint LocateDeviceNode(out uint node, string id, uint flags);
    /// <summary>读取设备启动状态。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_Status")]
    private static extern uint GetDeviceNodeStatus(out uint status, out uint problem, uint node, uint flags);
    /// <summary>读取驱动服务、名称和总线位置等原生注册属性。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_Registry_PropertyW")]
    private static extern uint GetDeviceProperty(uint node, uint property, out uint type, [Out] byte[] buffer, ref uint length, uint flags);

    /// <summary>原生逻辑处理器累计时间做差，频率直接读取处理器电源信息；频率变化不等同于热降频。</summary>
    private CpuHealth[] ReadWindowsCpus()
    {
        var count = Math.Min(1024, (int)GetActiveProcessorCount(ushort.MaxValue));
        if (count == 0) return [];
        var current = new ProcessorTime[count];
        var valid = NtQuerySystemInformation(8, current, Marshal.SizeOf<ProcessorTime>() * count, out var written) >= 0;
        var power = new ProcessorPower[count];
        var hasPower = CallNtPowerInformation(11, IntPtr.Zero, 0, power, Marshal.SizeOf<ProcessorPower>() * count) == 0;
        var result = new CpuHealth[count];
        for (var index = 0; index < count; index++)
        {
            double? load = null;
            if (valid && written >= (index + 1) * Marshal.SizeOf<ProcessorTime>() && _windowsCpu?.Length == count)
            {
                var total = current[index].Kernel + current[index].User - _windowsCpu[index].Kernel - _windowsCpu[index].User;
                var idle = current[index].Idle - _windowsCpu[index].Idle;
                if (total > 0 && idle >= 0 && idle <= total) load = (total - idle) * 100d / total;
            }
            result[index] = new($"CPU {index}", load, hasPower && power[index].CurrentMHz > 0 ? power[index].CurrentMHz : null,
                hasPower && power[index].MaximumMHz > 0 ? power[index].MaximumMHz : null, null,
                FrequencyLimitMHz: hasPower && power[index].LimitMHz > 0 ? power[index].LimitMHz : null);
        }
        _windowsCpu = valid ? current : null;
        return result;
    }

    /// <summary>内存可用量、提交压力及实际页面文件用量由原生只读接口提供，不启动额外的系统命令。</summary>
    private static HealthMetric[] ReadWindowsMemoryHealth()
    {
        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        var hasMemory = GlobalMemoryStatusEx(ref memory);
        var performance = new PerformanceInfo { Size = (uint)Marshal.SizeOf<PerformanceInfo>() };
        var hasPerformance = GetPerformanceInfo(ref performance, performance.Size);
        ulong pageTotal = 0, pageUsed = 0;
        PageFileCallback callback = (IntPtr context, ref PageFileInfo info, string name) =>
        {
            pageTotal += info.TotalSize.ToUInt64();
            pageUsed += info.TotalInUse.ToUInt64();
            return true;
        };
        var hasPageFiles = EnumPageFiles(callback, IntPtr.Zero);
        var pageStatus = hasPageFiles ? HealthReadStatus.Ok : Marshal.GetLastPInvokeError() == 5 ? HealthReadStatus.Denied : HealthReadStatus.Failed;
        var commitLimit = performance.CommitLimit.ToUInt64();
        return [Metric("memoryAvailable", hasMemory ? memory.AvailablePhysical : null, "B", "GlobalMemoryStatusEx"),
            new("swapTotal", null, hasPageFiles ? pageTotal * (double)Environment.SystemPageSize : null, "B", pageStatus, "EnumPageFiles"),
            new("swapUsed", null, hasPageFiles ? pageUsed * (double)Environment.SystemPageSize : null, "B", pageStatus, "EnumPageFiles"),
            Metric("commitPercent", hasPerformance && commitLimit > 0 ? performance.CommitTotal.ToUInt64() * 100d / commitLimit : null, "%", "GetPerformanceInfo")];
    }

    /// <summary>逻辑处理器累计时间，内核时间已包含空闲时间。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessorTime
    {
        /// <summary>内核以一百纳秒为单位提供的时间和中断计数。</summary>
        public long Idle, Kernel, User, Dpc, Interrupt;
        /// <summary>中断累计次数与原生结构对齐。</summary>
        public uint InterruptCount;
    }
    /// <summary>处理器电源信息中的当前、最高及限制频率。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessorPower
    {
        /// <summary>频率单位为 MHz，空闲字段只用于保持原生结构布局。</summary>
        public uint Number, MaximumMHz, CurrentMHz, LimitMHz, MaxIdle, CurrentIdle;
    }
    /// <summary>系统物理内存与页面文件的原生容量结构。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        /// <summary>调用方提供结构长度，系统填充内存负载百分比。</summary>
        public uint Length, Load;
        /// <summary>容量单位为字节。</summary>
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }
    /// <summary>系统提交容量使用指针宽度的页面计数。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct PerformanceInfo
    {
        /// <summary>结构长度。</summary>
        public uint Size;
        /// <summary>原生页面计数，顺序与 PERFORMANCE_INFORMATION 一致。</summary>
        public UIntPtr CommitTotal, CommitLimit, CommitPeak, PhysicalTotal, PhysicalAvailable, SystemCache, KernelTotal, KernelPaged, KernelNonpaged, PageSize;
        /// <summary>句柄、进程与线程总数。</summary>
        public uint Handles, Processes, Threads;
    }
    /// <summary>单个页面文件的实际分配与当前使用页面数。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct PageFileInfo
    {
        /// <summary>结构大小与原生保留字段。</summary>
        public uint Size, Reserved;
        /// <summary>全部为页面数。</summary>
        public UIntPtr TotalSize, TotalInUse, PeakUsage;
    }
    /// <summary>页面文件枚举只在调用期间累计标量，不保存文件路径。</summary>
    private delegate bool PageFileCallback(IntPtr context, ref PageFileInfo info, [MarshalAs(UnmanagedType.LPWStr)] string name);
    /// <summary>查询系统全部逻辑处理器数量。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernel32.dll")]
    private static extern uint GetActiveProcessorCount(ushort group);
    /// <summary>读取每个逻辑处理器的累计时间。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("ntdll.dll")]
    private static extern int NtQuerySystemInformation(int informationClass, [Out] ProcessorTime[] data, int length, out int returnLength);
    /// <summary>读取处理器电源管理频率信息。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("powrprof.dll")]
    private static extern uint CallNtPowerInformation(int level, IntPtr input, int inputLength, [Out] ProcessorPower[] data, int outputLength);
    /// <summary>读取物理可用内存。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus data);
    /// <summary>读取系统提交内存压力。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetPerformanceInfo(ref PerformanceInfo data, uint size);
    /// <summary>枚举实际页面文件，空清单表示未配置交换文件。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("psapi.dll", EntryPoint = "EnumPageFilesW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumPageFiles(PageFileCallback callback, IntPtr context);

    /// <summary>全部诊断均为只读查询；单个类不可用时保留其它来源，避免要求安装硬件驱动。</summary>
    private const string QueryScript = """
        [Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
        $ErrorActionPreference = 'Stop'
        $sources = [System.Collections.Generic.List[object]]::new()
        # 每个类独立记录成功或失败，失败来源不丢弃其他来源的数据。
        function Query($class, $namespace = 'root/cimv2', $filter = $null) {
            $watch = [System.Diagnostics.Stopwatch]::StartNew()
            try {
                $arguments = @{ Namespace=$namespace; ClassName=$class; OperationTimeoutSec=2; ErrorAction='Stop' }
                if ($filter) { $arguments.Filter = $filter }
                $items = @(Get-CimInstance @arguments)
                $sources.Add(@{ key='windowsCim'; text=$class; value=$watch.Elapsed.TotalMilliseconds; unit='ms'; status='Ok'; source=$namespace })
                $items
            }
            catch {
                $status = if ($_.Exception.HResult -eq -2147024891 -or $_.Exception.StatusCode -eq 2) { 'Denied' } elseif ($_.Exception.StatusCode -in @(3,5,6,7)) { 'Unsupported' } else { 'Failed' }
                $sources.Add(@{ key='windowsCim'; text=$class; value=$watch.Elapsed.TotalMilliseconds; unit='ms'; status=$status; source=$namespace })
            }
        }
        # 空文本代表当前源未提供，不能转换为正常的空字符串。
        function Text($key, $value, $source) {
            @{ key=$key; text=if ($null -eq $value) { $null } else { [string]$value }; value=$null; unit=''; status=if ([string]::IsNullOrWhiteSpace([string]$value)) { 'Unsupported' } else { 'Ok' }; source=$source }
        }
        # 数值始终保留原单位，空值不强制转换为零。
        function Number($key, $value, $unit, $source, $label=$null) {
            @{ key=$key; text=$label; value=if ($null -eq $value) {$null} else {[double]$value}; unit=$unit; status=if ($null -eq $value) {'Unsupported'} else {'Ok'}; source=$source }
        }
        $identity = @()
        if ($identityRequested) {
            $system = Query 'Win32_ComputerSystem' | Select-Object -First 1
            $board = Query 'Win32_BaseBoard' | Select-Object -First 1
            $bios = Query 'Win32_BIOS' | Select-Object -First 1
            $processor = Query 'Win32_Processor' | Select-Object -First 1
            $identity = @((Text 'manufacturer' $system.Manufacturer 'CIM'), (Text 'deviceModel' $system.Model 'CIM'),
                (Text 'board' $board.Product 'CIM'), (Text 'firmware' $bios.SMBIOSBIOSVersion 'CIM'),
                (Text 'firmwareDate' $bios.ReleaseDate 'CIM'), (Text 'processor' $processor.Name 'CIM'))
        }
        $sensors = @()
        $sensors += @(Query 'MSAcpi_ThermalZoneTemperature' 'root/wmi' | Select-Object -First 64 | ForEach-Object { Number 'temperature' (($_.CurrentTemperature/10.0)-273.15) '°C' 'ACPI thermal zone' $_.InstanceName })
        $sensors += @(Query 'Win32_Fan' | Select-Object -First 32 | ForEach-Object { Text 'fanState' $_.Status $_.Name; Number 'fanTarget' $_.DesiredSpeed 'RPM' 'CIM desired speed' $_.Name })
        $sensors += @(Query 'Win32_Battery' | Select-Object -First 16 | ForEach-Object { Number 'battery' $_.EstimatedChargeRemaining '%' 'CIM' $_.Name; Text 'batteryState' $_.BatteryStatus 'CIM' })
        $sensors += @(Query 'Win32_PowerSupply' | Select-Object -First 16 | ForEach-Object { Text 'powerState' $_.Status $_.Name })
        foreach ($entry in @(@('temperature','°C'), @('fan','RPM'), @('battery','%'), @('powerOnline',''))) {
            if (-not ($sensors | Where-Object key -eq $entry[0])) { $sensors += Number $entry[0] $null $entry[1] 'Windows CIM' }
        }
        $adapters = @(Query 'MSFT_NetAdapter' 'root/StandardCimv2' | Select-Object -First 128 | ForEach-Object {
            @{ id=[string]$_.InterfaceGuid; name=[string]$_.Name; description=''; kind=''; state=''; mac=''; addresses=@(); gateways=@(); dns=@();
                speedBits=$_.ReceiveLinkSpeed; duplex=if ($_.MediaDuplexState -eq 1) {'Half'} elseif ($_.MediaDuplexState -eq 2) {'Full'} else {$null};
                linkDownCount=$null; status='Ok' }
        })
        $reliability = @(Query 'MSFT_StorageReliabilityCounter' 'root/Microsoft/Windows/Storage')
        $smart = @(Query 'MSStorageDriver_FailurePredictStatus' 'root/wmi')
        $physical = @(Query 'Win32_DiskDrive')
        $disks = @($physical | Select-Object -First 128 | ForEach-Object {
            $device = $_
            $number = [string]$device.Index
            $health = $reliability | Where-Object { [string]$_.DeviceId -eq $number } | Select-Object -First 1
            $prediction = $smart | Where-Object { $_.InstanceName -like "$($device.PNPDeviceID)*" } | Select-Object -First 1
            $values = @((Number 'temperature' $health.Temperature '°C' 'StorageReliabilityCounter'),
                (Number 'wearUsed' $health.Wear '%' 'StorageReliabilityCounter'), (Number 'powerOnHours' $health.PowerOnHours 'h' 'StorageReliabilityCounter'),
                (Number 'mediaErrors' $(if ($health) {[double]$health.ReadErrorsUncorrected+[double]$health.WriteErrorsUncorrected}) '' 'StorageReliabilityCounter'),
                (Text 'driveStatus' $device.Status 'Win32_DiskDrive'),
                (Text 'smart' $(if ($prediction) { if ($prediction.PredictFailure) {'Failed'} else {'Passed'} }) 'FailurePredictStatus'))
            @{ name=$number; model=$device.Model; health=$values; status='WarmingUp' }
        })
        @{ identity=$identity; sensors=$sensors; networks=$adapters; disks=$disks; sources=@($sources.ToArray()) } | ConvertTo-Json -Depth 10 -Compress
        """;
}
