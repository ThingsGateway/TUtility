using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace TUtility;

/// <summary>读取 Linux 内核的只读统计与设备健康信息，不打开串口或扫描业务目录。</summary>
public partial class MachineInfo
{
    /// <summary>只保留当前设备的前一组累计计数，热插拔后整批替换。</summary>
    private Dictionary<string, long[]> _linuxCpu = new(StringComparer.Ordinal);
    /// <summary>热降频差量只与同一逻辑核上一读数比较，不把历史事件当作当前持续降频。</summary>
    private Dictionary<string, long> _linuxThrottles = new(StringComparer.Ordinal);
    /// <summary>磁盘累计计数与前一采样时间共同计算区间速率。</summary>
    private Dictionary<string, (long Timestamp, long[] Counters)> _linuxDisks = new(StringComparer.Ordinal);
    /// <summary>硬件身份在进程存续期间只读取一次。</summary>
    private HealthMetric[]? _linuxIdentity;

    /// <summary>所有源按当前系统能力提供数据，失败源不阻断其它资源。</summary>
    internal async Task<SystemHealthSnapshot> ReadLinuxHealthAsync(CancellationToken token)
    {
        var sources = new List<HealthMetric>();
        var memory = ReadNamedValues(ReadFile("/proc/meminfo"));
        var memoryMetrics = new List<HealthMetric>
        {
            Metric("memoryAvailable", Number(memory, "MemAvailable") * 1024, "B", "procfs"),
            Metric("swapTotal", Number(memory, "SwapTotal") * 1024, "B", "procfs"),
            Metric("swapUsed", (Number(memory, "SwapTotal") - Number(memory, "SwapFree")) * 1024, "B", "procfs")
        };
        var pressure = ReadFile("/proc/pressure/memory");
        foreach (var line in pressure?.Split('\n') ?? [])
        {
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;
            var avg = parts.FirstOrDefault(part => part.StartsWith("avg10=", StringComparison.Ordinal));
            memoryMetrics.Add(Metric(parts[0] == "some" ? "memoryPressureSome" : "memoryPressureFull", ParseNumber(avg?[6..]), "%", "PSI avg10"));
        }
        if (pressure == null) memoryMetrics.Add(Metric("memoryPressureSome", null, "%", "PSI"));
        var sensors = ReadSensors(out var coreTemperatures);
        var cpus = ReadLinuxCpus(coreTemperatures);
        var disks = await ReadDisksAsync(token).ConfigureAwait(false);
        var cellular = await ReadCellularAsync(token).ConfigureAwait(false);
        sensors.AddRange(cellular);
        sources.Add(new("kernel", null, null, "", File.Exists("/proc/stat") ? HealthReadStatus.Ok : HealthReadStatus.Unsupported, "procfs / sysfs"));
        return new SystemHealthSnapshot
        {
            Identity = _linuxIdentity ??= ReadLinuxHealthIdentity(),
            Memory = memoryMetrics.ToArray(),
            Sensors = sensors.ToArray(),
            Cpus = cpus,
            Disks = disks,
            Volumes = ReadLinuxVolumes(),
            Interfaces = await ReadInterfacesAsync(token).ConfigureAwait(false),
            Sources = sources.ToArray()
        };
    }

    /// <summary>累计处理器时间以内核时钟计数计算，首次读取不伪造负载。</summary>
    private CpuHealth[] ReadLinuxCpus(Dictionary<string, double> coreTemperatures)
    {
        var current = ParseCpuCounters(ReadFile("/proc/stat") ?? "");
        var result = new List<CpuHealth>();
        var thermal = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var (name, counters) in current)
        {
            double? load = null;
            if (_linuxCpu.TryGetValue(name, out var previous))
            {
                var total = counters[0] - previous[0];
                var idle = counters[1] - previous[1];
                if (total > 0 && idle >= 0) load = Math.Clamp((total - idle) * 100d / total, 0, 100);
            }
            var folder = $"/sys/devices/system/cpu/{name}";
            var frequency = ParseNumber(ReadFile(folder + "/cpufreq/scaling_cur_freq")) / 1000;
            var maximum = ParseNumber(ReadFile(folder + "/cpufreq/cpuinfo_max_freq")) / 1000;
            var throttles = ParseNumber(ReadFile(folder + "/thermal_throttle/core_throttle_count"));
            long? delta = null;
            if (throttles.HasValue)
            {
                thermal[name] = (long)throttles.Value;
                if (_linuxThrottles.TryGetValue(name, out var previousThrottle) && throttles.Value >= previousThrottle) delta = (long)throttles.Value - previousThrottle;
            }
            var core = ReadFile(folder + "/topology/core_id");
            var package = ReadFile(folder + "/topology/physical_package_id");
            result.Add(new(name, load, frequency, maximum, throttles.HasValue ? (long)throttles.Value : null,
                coreTemperatures.TryGetValue($"{package}:{core}", out var temperature) ? temperature : null,
                ParseNumber(ReadFile(folder + "/cpufreq/scaling_max_freq")) / 1000, delta));
        }
        _linuxCpu = current;
        _linuxThrottles = thermal;
        return result.ToArray();
    }

    /// <summary>忽略 guest 字段，避免其与 user、nice 重复计入总处理器时间。</summary>
    internal static Dictionary<string, long[]> ParseCpuCounters(string text)
    {
        var result = new Dictionary<string, long[]>(StringComparer.Ordinal);
        foreach (var line in text.Split('\n'))
        {
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 5 || !parts[0].StartsWith("cpu", StringComparison.Ordinal) || parts[0] == "cpu" || result.Count >= 1024) continue;
            var values = parts.Skip(1).Take(8).Select(part => long.TryParse(part, out var value) ? value : 0).ToArray();
            result[parts[0]] = [values.Sum(), values[3] + (values.Length > 4 ? values[4] : 0)];
        }
        return result;
    }

    /// <summary>身份仅来自 DMI、设备树和 CPU 描述，不将 UUID 或序列号用作遥测标识。</summary>
    private static HealthMetric[] ReadLinuxHealthIdentity()
    {
        var cpu = ReadFile("/proc/cpuinfo")?.Split('\n').FirstOrDefault(line => line.StartsWith("model name", StringComparison.Ordinal) || line.StartsWith("Hardware", StringComparison.Ordinal));
        return [Text("manufacturer", ReadFile("/sys/class/dmi/id/sys_vendor"), "DMI"),
            Text("deviceModel", ReadFile("/sys/class/dmi/id/product_name") ?? ReadFile("/sys/firmware/devicetree/base/model"), "DMI / device tree"),
            Text("board", ReadFile("/sys/class/dmi/id/board_name"), "DMI"),
            Text("firmware", ReadFile("/sys/class/dmi/id/bios_version"), "DMI"),
            Text("firmwareDate", ReadFile("/sys/class/dmi/id/bios_date"), "DMI"),
            Text("processor", cpu?.Split(':', 2).LastOrDefault()?.Trim(), "procfs")];
    }

    /// <summary>使用 hwmon 原始通道标签辨认温度、风扇与电压，不把空传感器读作零。</summary>
    private static List<HealthMetric> ReadSensors(out Dictionary<string, double> coreTemperatures)
    {
        var result = new List<HealthMetric>();
        coreTemperatures = new(StringComparer.Ordinal);
        foreach (var directory in Directories("/sys/class/hwmon").Take(64))
        {
            var name = ReadFile(directory + "/name") ?? Path.GetFileName(directory);
            string? package = null;
            if (name == "coretemp")
            {
                try { package = new DirectoryInfo(directory).ResolveLinkTarget(true)?.FullName.Split('/').FirstOrDefault(segment => segment.StartsWith("coretemp.", StringComparison.Ordinal))?[9..]; }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { }
            }
            foreach (var file in Files(directory, "*_input").Take(64))
            {
                var sensor = Path.GetFileName(file).Replace("_input", "", StringComparison.Ordinal);
                var key = sensor.StartsWith("temp", StringComparison.Ordinal) ? "temperature" : sensor.StartsWith("fan", StringComparison.Ordinal) ? "fan" : sensor.StartsWith("in", StringComparison.Ordinal) ? "voltage" : null;
                if (key == null) continue;
                var value = ParseNumber(ReadFile(file));
                if (key is "temperature" or "voltage") value /= 1000;
                var label = ReadFile(directory + "/" + sensor + "_label");
                if (package != null && key == "temperature" && label?.StartsWith("Core ", StringComparison.Ordinal) == true && value.HasValue)
                    coreTemperatures[$"{package}:{label[5..]}"] = value.Value;
                result.Add(new(key, label ?? $"{name} / {sensor}", value, key == "temperature" ? "°C" : key == "fan" ? "RPM" : "V", value.HasValue ? HealthReadStatus.Ok : HealthReadStatus.Failed, "hwmon"));
                if (result.Count >= 256) return result;
            }
        }
        if (!result.Any(item => item.Key == "temperature"))
            foreach (var zone in Directories("/sys/class/thermal", "thermal_zone*").Take(64))
                result.Add(new("temperature", ReadFile(zone + "/type"), ParseNumber(ReadFile(zone + "/temp")) / 1000, "°C", File.Exists(zone + "/temp") ? HealthReadStatus.Ok : HealthReadStatus.Unsupported, "thermal zone"));
        foreach (var supply in Directories("/sys/class/power_supply").Take(32))
        {
            var name = Path.GetFileName(supply);
            if (ReadFile(supply + "/type") == "Battery")
            {
                result.Add(new("battery", name, ParseNumber(ReadFile(supply + "/capacity")), "%", HealthReadStatus.Ok, "power_supply"));
                result.Add(Text("batteryState", ReadFile(supply + "/status"), name));
            }
            else result.Add(Text("powerOnline", ReadFile(supply + "/online"), name));
        }
        foreach (var (key, unit) in new[] { ("temperature", "°C"), ("fan", "RPM"), ("battery", "%"), ("powerOnline", "") })
            if (!result.Any(item => item.Key == key)) result.Add(Metric(key, null, unit, "sysfs"));
        return result;
    }

    /// <summary>通过 ModemManager 的只读查询读取已存在的蜂窝设备，不发送 AT 命令或打开串口。</summary>
    private static async Task<HealthMetric[]> ReadCellularAsync(CancellationToken token)
    {
        var tool = File.Exists("/usr/bin/mmcli") ? "/usr/bin/mmcli" : null;
        if (tool == null) return [Metric("cellular", null, "", "ModemManager")];
        var listed = await ReadHealthCommandAsync(tool, ["-L", "-J"], token).ConfigureAwait(false);
        if (listed.Output == null || listed.Status != HealthReadStatus.Ok) return [new("cellular", null, null, "", listed.Status, "ModemManager")];
        try
        {
            using var document = JsonDocument.Parse(listed.Output);
            var modems = document.RootElement.GetProperty("modem-list");
            var modem = modems.GetArrayLength() > 0 ? modems[0].GetString() : null;
            if (modem == null) return [Metric("cellular", null, "", "ModemManager")];
            var id = modem.Split('/').Last();
            if (!uint.TryParse(id, out _)) return [Metric("cellular", null, "", "ModemManager")];
            var read = await ReadHealthCommandAsync(tool, ["-m", id, "-J"], token).ConfigureAwait(false);
            if (read.Output == null) return [new("cellular", null, null, "", read.Status, "ModemManager")];
            using var info = JsonDocument.Parse(read.Output);
            var generic = info.RootElement.GetProperty("modem").GetProperty("generic");
            var quality = generic.GetProperty("signal-quality").GetProperty("value").ToString();
            return [Metric("cellularSignal", ParseNumber(quality), "%", "ModemManager"), Text("cellularTechnology", generic.GetProperty("access-technologies").ToString(), "ModemManager")];
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException) { return [new("cellular", null, null, "", HealthReadStatus.Failed, "ModemManager")]; }
    }

    /// <summary>磁盘速率由两次内核累计计数计算；扇区计数按内核规定的五百一十二字节换算。</summary>
    private async Task<DiskHealth[]> ReadDisksAsync(CancellationToken token)
    {
        var current = new Dictionary<string, (long Timestamp, long[] Counters)>(StringComparer.Ordinal);
        var result = new List<DiskHealth>();
        foreach (var directory in Directories("/sys/block").Take(128))
        {
            var name = Path.GetFileName(directory);
            if (name.StartsWith("loop", StringComparison.Ordinal) || name.StartsWith("ram", StringComparison.Ordinal)) continue;
            var fields = (ReadFile(directory + "/stat") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length < 11) continue;
            var values = fields.Select(value => long.TryParse(value, out var number) ? number : 0).ToArray();
            var timestamp = Stopwatch.GetTimestamp();
            current[name] = (timestamp, values);
            long[]? delta = null;
            var elapsed = 0d;
            if (_linuxDisks.TryGetValue(name, out var previous))
            {
                elapsed = Stopwatch.GetElapsedTime(previous.Timestamp, timestamp).TotalSeconds;
                if (elapsed > 0 && values.Length == previous.Counters.Length && values[0] >= previous.Counters[0] && values[4] >= previous.Counters[4]
                    && values[2] >= previous.Counters[2] && values[6] >= previous.Counters[6])
                    delta = values.Zip(previous.Counters, (left, right) => Math.Max(0, left - right)).ToArray();
            }
            var health = await ReadDiskHealthAsync(name, directory, token).ConfigureAwait(false);
            result.Add(new(name, ReadFile(directory + "/device/model") ?? ReadFile(directory + "/device/name"),
                delta == null ? null : delta[2] * 512d / elapsed, delta == null ? null : delta[6] * 512d / elapsed,
                delta == null ? null : delta[0] / elapsed, delta == null ? null : delta[4] / elapsed,
                delta == null || delta[0] == 0 ? null : (double)delta[3] / delta[0], delta == null || delta[4] == 0 ? null : (double)delta[7] / delta[4],
                delta == null ? null : Math.Clamp(delta[9] / elapsed / 10, 0, 100), health, delta == null ? HealthReadStatus.WarmingUp : HealthReadStatus.Ok));
        }
        _linuxDisks = current;
        return result.ToArray();
    }

    /// <summary>读取 eMMC 寿命区间与预警；SMART 不唤醒休眠设备，整体期限结束后不再启动工具。</summary>
    private static async Task<HealthMetric[]> ReadDiskHealthAsync(string name, string directory, CancellationToken token)
    {
        var lifetime = ReadFile(directory + "/device/life_time");
        if (lifetime != null)
            return [Text("emmcLifeTime", lifetime, "EXT_CSD life_time"), Text("emmcPreEol", ReadFile(directory + "/device/pre_eol_info"), "EXT_CSD pre_eol_info")];
        var tool = File.Exists("/usr/sbin/smartctl") ? "/usr/sbin/smartctl" : File.Exists("/usr/bin/smartctl") ? "/usr/bin/smartctl" : null;
        if (tool == null) return [Metric("smart", null, "", "smartctl")];
        if (token.IsCancellationRequested) return [new("smart", null, null, "", HealthReadStatus.Failed, "smartctl timeout")];
        var read = await ReadHealthCommandAsync(tool, ["-n", "standby,0", "-H", "-A", "-j", "/dev/" + name], token).ConfigureAwait(false);
        if (string.IsNullOrEmpty(read.Output)) return [new("smart", null, null, "", read.Status, "smartctl")];
        try
        {
            using var document = JsonDocument.Parse(read.Output);
            var root = document.RootElement;
            var result = new List<HealthMetric>();
            if (root.TryGetProperty("smart_status", out var status)) result.Add(Text("smart", status.GetProperty("passed").GetBoolean() ? "Passed" : "Failed", "SMART"));
            if (root.TryGetProperty("temperature", out var temperature)) result.Add(Metric("temperature", temperature.GetProperty("current").GetDouble(), "°C", "SMART"));
            if (root.TryGetProperty("nvme_smart_health_information_log", out var nvme))
            {
                if (nvme.TryGetProperty("percentage_used", out var used)) result.Add(Metric("wearUsed", used.GetDouble(), "%", "NVMe SMART"));
                if (nvme.TryGetProperty("available_spare", out var spare)) result.Add(Metric("availableSpare", spare.GetDouble(), "%", "NVMe SMART"));
                if (nvme.TryGetProperty("media_errors", out var errors)) result.Add(Metric("mediaErrors", errors.GetDouble(), "", "NVMe SMART"));
            }
            if (root.TryGetProperty("ata_smart_attributes", out var ata) && ata.TryGetProperty("table", out var table))
                foreach (var attribute in table.EnumerateArray().Take(64))
                    if (attribute.GetProperty("id").GetInt32() is 5 or 9 or 177 or 179 or 181 or 182 or 187 or 197 or 198 or 202 or 231 or 233)
                        result.Add(new("smartAttribute", attribute.GetProperty("name").GetString(), attribute.GetProperty("raw").GetProperty("value").GetDouble(), "", HealthReadStatus.Ok, "ATA SMART raw"));
            return result.Count > 0 ? result.ToArray() : [new("smart", null, null, "", read.Status == HealthReadStatus.Ok ? HealthReadStatus.Unsupported : read.Status, "smartctl")];
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException) { return [new("smart", null, null, "", HealthReadStatus.Failed, "smartctl")]; }
    }

    /// <summary>只枚举本地固定卷，statvfs 失败不妨碍其余挂载点。</summary>
    private static VolumeHealth[] ReadLinuxVolumes()
    {
        var result = new List<VolumeHealth>();
        foreach (var drive in DriveInfo.GetDrives().Where(drive => drive.DriveType is DriveType.Fixed or DriveType.Removable).Take(128))
        {
            try
            {
                if (!drive.IsReady) continue;
                FileSystemStat data = default;
                var status = IntPtr.Size == 8 && StatVfs(drive.Name, out data) == 0;
                result.Add(new(drive.Name, drive.DriveFormat, drive.TotalSize, drive.AvailableFreeSpace, status ? data.Files : null, status ? data.FreeFiles : null, HealthReadStatus.Ok));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { result.Add(new(drive.Name, "", null, null, null, null, exception is UnauthorizedAccessException ? HealthReadStatus.Denied : HealthReadStatus.Failed)); }
        }
        return result.ToArray();
    }

    /// <summary>USB 读取驱动绑定和协商速率；CAN 参数只用 ip 的只读查询，不打开设备节点。</summary>
    private static async Task<FieldInterfaceHealth[]> ReadInterfacesAsync(CancellationToken token)
    {
        var rows = new List<FieldInterfaceHealth>();
        foreach (var usb in Directories("/sys/bus/usb/devices").Where(path => File.Exists(path + "/idVendor")).Take(128))
        {
            var name = ReadFile(usb + "/product") ?? Path.GetFileName(usb);
            var drivers = Directories(usb).Select(path => BoundDriver(path)).Prepend(BoundDriver(usb)).Where(driver => driver != null).Distinct().Take(32);
            var speed = ReadFile(usb + "/speed");
            var parameters = $"VID {ReadFile(usb + "/idVendor")} / PID {ReadFile(usb + "/idProduct")} / {ReadFile(usb + "/manufacturer")}";
            if (speed != null) parameters += $" / {speed} Mbit/s";
            var configuration = ReadFile(usb + "/bConfigurationValue");
            if (configuration != null) parameters += $" / configuration {configuration}";
            rows.Add(new(Path.GetFileName(usb), "USB", name, string.Join(", ", drivers), ReadFile(usb + "/power/runtime_status"), parameters, HealthReadStatus.Ok));
        }
        foreach (var net in Directories("/sys/class/net").Where(path => ReadFile(path + "/type") == "280").Take(128))
            rows.Add(new(Path.GetFileName(net), "CAN", Path.GetFileName(net), BoundDriver(net + "/device"), ReadFile(net + "/operstate"), null, HealthReadStatus.Ok));
        var tool = File.Exists("/usr/sbin/ip") ? "/usr/sbin/ip" : File.Exists("/sbin/ip") ? "/sbin/ip" : File.Exists("/usr/bin/ip") ? "/usr/bin/ip" : null;
        if (tool != null && rows.Any(row => row.Kind == "CAN") && !token.IsCancellationRequested)
        {
            var read = await ReadHealthCommandAsync(tool, ["-details", "-json", "link", "show", "type", "can"], token).ConfigureAwait(false);
            if (read.Output != null)
            {
                try
                {
                    using var document = JsonDocument.Parse(read.Output);
                    foreach (var item in document.RootElement.EnumerateArray().Take(128))
                    {
                        var id = item.GetProperty("ifname").GetString();
                        var index = rows.FindIndex(row => row.Kind == "CAN" && row.Id == id);
                        if (index < 0 || !item.TryGetProperty("linkinfo", out var info) || !info.TryGetProperty("info_data", out var data)) continue;
                        var parameters = new List<string>();
                        foreach (var key in new[] { "bittiming", "data_bittiming" })
                            if (data.TryGetProperty(key, out var timing))
                                foreach (var property in new[] { "bitrate", "sample_point", "tq", "prop_seg", "phase_seg1", "phase_seg2", "sjw" })
                                    if (timing.TryGetProperty(property, out var value)) parameters.Add($"{key}.{property}={value}");
                        if (data.TryGetProperty("ctrlmode", out var mode)) parameters.Add($"ctrlmode={mode}");
                        if (data.TryGetProperty("restart_ms", out var restart)) parameters.Add($"restart_ms={restart}");
                        rows[index] = rows[index] with { State = data.TryGetProperty("state", out var state) ? state.GetString() : rows[index].State, Parameters = string.Join(" / ", parameters) };
                    }
                }
                catch (Exception exception) when (exception is JsonException or InvalidOperationException or KeyNotFoundException) { }
            }
        }
        return rows.Take(512).ToArray();
    }

    /// <summary>驱动符号链接表示内核绑定关系，不把它宣称为用户进程独占句柄。</summary>
    private static string? BoundDriver(string path)
    {
        try { return new DirectoryInfo(path + "/driver").ResolveLinkTarget(true)?.Name; }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>内核统计文件限制一 MiB，缺失或无权限分别由调用点的状态表示。</summary>
    internal static string? ReadFile(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var reader = new StreamReader(stream);
            var buffer = new char[4096];
            var text = new System.Text.StringBuilder();
            int count;
            while ((count = reader.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (text.Length + count > 1024 * 1024) return null;
                text.Append(buffer, 0, count);
            }
            return text.ToString().Trim().Trim('\0');
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>按系统源里的数值语法读取，不将非法或缺失数据变成零。</summary>
    internal static double? ParseNumber(string? value) => double.TryParse(value?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number) ? number : null;
    /// <summary>meminfo 字段只提取数值部分，单位由调用者显式转换。</summary>
    private static Dictionary<string, string> ReadNamedValues(string? text) => (text ?? "").Split('\n').Select(line => line.Split(':', 2)).Where(parts => parts.Length == 2).ToDictionary(parts => parts[0], parts => parts[1].Trim().Split(' ')[0], StringComparer.Ordinal);
    /// <summary>读取命名统计项时保留缺失语义。</summary>
    private static double? Number(Dictionary<string, string> data, string name) => data.TryGetValue(name, out var value) ? ParseNumber(value) : null;
    /// <summary>数值状态由真实读取结果决定。</summary>
    internal static HealthMetric Metric(string key, double? value, string unit, string source) => new(key, null, value, unit, value.HasValue ? HealthReadStatus.Ok : HealthReadStatus.Unsupported, source);
    /// <summary>文本只返回有限的设备标识与状态。</summary>
    internal static HealthMetric Text(string key, string? value, string source) => new(key, value, null, "", string.IsNullOrWhiteSpace(value) ? HealthReadStatus.Unsupported : HealthReadStatus.Ok, source);
    /// <summary>枚举仅限系统设备目录的直接子项。</summary>
    private static string[] Directories(string path, string pattern = "*") { try { return Directory.GetDirectories(path, pattern); } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return []; } }
    /// <summary>传感器枚举不递归且不读取内容以外的业务文件。</summary>
    private static string[] Files(string path, string pattern) { try { return Directory.GetFiles(path, pattern); } catch (Exception exception) when (exception is IOException or UnauthorizedAccessException) { return []; } }

    /// <summary>Linux 六十四位 statvfs ABI 的文件系统与 inode 计数。</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct FileSystemStat
    {
        /// <summary>块大小与容量计数。</summary>
        public ulong BlockSize, FragmentSize, Blocks, FreeBlocks, AvailableBlocks;
        /// <summary>inode 总数、空闲与可用计数。</summary>
        public ulong Files, FreeFiles, AvailableFiles;
        /// <summary>文件系统标识、标记与文件名上限。</summary>
        public ulong FileSystemId, Flags, NameMaximum;
        /// <summary>ABI 预留空间。</summary>
        public int Spare0, Spare1, Spare2, Spare3, Spare4, Spare5;
    }

    /// <summary>只读查询挂载点统计，不分配文件或刷新磁盘。</summary>
    [DllImport("libc", EntryPoint = "statvfs", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
    private static extern int StatVfs([MarshalAs(UnmanagedType.LPUTF8Str)] string path, out FileSystemStat stat);
}
