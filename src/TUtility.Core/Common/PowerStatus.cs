using System.Runtime.InteropServices;
using System.Text.Json.Serialization;

namespace TUtility;

/// <summary>系统电源状态</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PowerLineStatus>))]
public enum PowerLineStatus
{
    /// <summary>脱机状态</summary>
    Offline = 0,
    /// <summary>联机状态</summary>
    Online = 1,
    /// <summary>电源状态未知</summary>
    Unknown = 255
}

/// <summary>充电状态信息</summary>
[Flags]
[JsonConverter(typeof(JsonStringEnumConverter<BatteryChargeStatus>))]
public enum BatteryChargeStatus
{
    /// <summary>指示电池能量级别较高</summary>
    High = 1,
    /// <summary>指示电池能量级别较低</summary>
    Low = 2,
    /// <summary>指示电池能量严重不足</summary>
    Critical = 4,
    /// <summary>指示电池正在充电</summary>
    Charging = 8,
    /// <summary>指示没有电池存在</summary>
    NoSystemBattery = 0x80,
    /// <summary>指示未知电池状态</summary>
    Unknown = 0xFF
}

/// <summary>电源状态</summary>
public partial class PowerStatus
{
    /// <summary>每次读取由系统调用填充，不缓存过期的电源状态。</summary>
    private SYSTEM_POWER_STATUS systemPowerStatus;

    /// <summary>当前的系统电源状态</summary>
    public PowerLineStatus PowerLineStatus
    {
        get
        {
            UpdateSystemPowerStatus();
            return (PowerLineStatus)systemPowerStatus.ACLineStatus;
        }
    }

    /// <summary>当前的电池电量状态</summary>
    public BatteryChargeStatus BatteryChargeStatus
    {
        get
        {
            UpdateSystemPowerStatus();
            return (BatteryChargeStatus)systemPowerStatus.BatteryFlag;
        }
    }

    /// <summary>报告的主电池电源的完全充电寿命（以秒为单位）</summary>
    public Int32 BatteryFullLifetime
    {
        get
        {
            UpdateSystemPowerStatus();
            return systemPowerStatus.BatteryFullLifeTime;
        }
    }

    /// <summary>电池剩余比例；查询失败或系统报告未知时返回负一。</summary>
    public Single BatteryLifePercent
    {
        get
        {
            return UpdateSystemPowerStatus() && systemPowerStatus.BatteryLifePercent <= 100 ? systemPowerStatus.BatteryLifePercent / 100f : -1;
        }
    }

    /// <summary>电池的剩余使用时间的近似秒数</summary>
    public Int32 BatteryLifeRemaining
    {
        get
        {
            UpdateSystemPowerStatus();
            return systemPowerStatus.BatteryLifeTime;
        }
    }

    /// <summary>返回系统查询是否成功，避免把默认结构或未知哨兵当作满电。</summary>
    private bool UpdateSystemPowerStatus() => GetSystemPowerStatus(ref systemPowerStatus);
    [LibraryImport("kernel32.dll", SetLastError = false, EntryPoint = "GetSystemPowerStatus")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemPowerStatus(ref SYSTEM_POWER_STATUS systemPowerStatus);

    struct SYSTEM_POWER_STATUS
    {
        public Byte ACLineStatus;

        public Byte BatteryFlag;

        public Byte BatteryLifePercent;

        public Byte Reserved1;

        public Int32 BatteryLifeTime;

        public Int32 BatteryFullLifeTime;
    }
}
