using System.ComponentModel;

using TUtility.StringExtension;


namespace TUtility;

/// <summary>
/// 机器信息。
/// </summary>
public partial class MachineInfo : IDisposable
{
    /// <summary>系统名称</summary>
    [DisplayName("系统名称")]
    public String? OSName { get; set; }

    /// <summary>系统版本</summary>
    [DisplayName("系统版本")]
    public String? OSVersion { get; set; }

    /// <summary>产品名称</summary>
    [DisplayName("产品名称")]
    public String? Product { get; set; }

    /// <summary>制造商</summary>
    [DisplayName("制造商")]
    public String? Vendor { get; set; }

    /// <summary>处理器型号</summary>
    [DisplayName("处理器型号")]
    public String? Processor { get; set; }

    /// <summary>硬件唯一标识。取主板编码，部分品牌存在重复</summary>
    [DisplayName("硬件唯一标识")]
    public String? UUID { get; set; }

    /// <summary>软件唯一标识。系统标识，操作系统重装后更新，Linux系统的machine_id，Android的android_id，Ghost系统存在重复</summary>
    [DisplayName("软件唯一标识")]
    public String? Guid { get; set; }

    /// <summary>计算机序列号。适用于品牌机，跟笔记本标签显示一致</summary>
    [DisplayName("计算机序列号")]
    public String? Serial { get; set; }

    /// <summary>主板。序列号或家族信息</summary>
    [DisplayName("主板")]
    public String? Board { get; set; }

    /// <summary>磁盘序列号</summary>
    [DisplayName("磁盘序列号")]
    public String? DiskID { get; set; }

    /// <summary>进程内共享的机器信息，仅在身份初始化完成后发布。</summary>
    private static MachineInfo? _current;

    /// <summary>机器身份的首次创建与释放后重建串行执行。</summary>
    private static readonly object CurrentSync = new();

    /// <summary>并发读取只初始化一次，初始化失败或共享实例释放后允许重建。</summary>
    public static MachineInfo GetCurrent()
    {
        if (Volatile.Read(ref _current) is { } current) return current;
        lock (CurrentSync)
        {
            if (_current is { } initialized) return initialized;
            var machine = new MachineInfo();
            try
            {
                machine.Init();
                Volatile.Write(ref _current, machine);
                return machine;
            }
            catch
            {
                machine.Dispose();
                throw;
            }
        }
    }

    /// <summary>初始化并规范化机器身份后发布资源快照；缺失标识使用实例内固定随机值，已释放实例拒绝重启。</summary>
    public void Init()
    {
        _stopping.Token.ThrowIfCancellationRequested();
        var osv = Environment.OSVersion;
        if (string.IsNullOrEmpty(OSVersion)) OSVersion = osv.Version.ToString();
        if (string.IsNullOrEmpty(OSName)) OSName = (osv.ToString()).TrimStart("Microsoft").TrimEnd(OSVersion).Trim();
        Guid ??= string.Empty;

        try
        {
            if (OperatingSystem.IsWindows())
                LoadWindowsInfo();
            else if (OperatingSystem.IsLinux())
                LoadLinuxInfo();
            else if (OperatingSystem.IsMacOS())
                LoadMacInfo();
        }
        catch (Exception ex)
        {
            if (CoreTrace.IsEnabled(TraceEventType.Verbose)) CoreTrace.Write(TraceEventType.Error, error: ex);
        }

        _stopping.Token.ThrowIfCancellationRequested();
        OSName = OSName?.Trim().TrimInvisible();
        OSVersion = OSVersion?.Trim().TrimInvisible();
        Product = Product?.Trim().TrimInvisible();
        Processor = Processor?.Trim().TrimInvisible();
        UUID = UUID?.Trim().TrimInvisible();
        Guid = Guid?.Trim().TrimInvisible();
        Serial = Serial?.Trim().TrimInvisible();
        Board = Board?.Trim().TrimInvisible();
        DiskID = DiskID?.Trim().TrimInvisible();

        if (string.IsNullOrEmpty(Guid)) Guid = $"0-{System.Guid.NewGuid().ToString()}";
        if (string.IsNullOrEmpty(UUID)) UUID = $"0-{System.Guid.NewGuid().ToString()}";

        try
        {
            Refresh();
        }
        catch (Exception ex)
        {
            if (CoreTrace.IsEnabled(TraceEventType.Verbose)) CoreTrace.Write(TraceEventType.Error, error: ex);
        }
    }
}
