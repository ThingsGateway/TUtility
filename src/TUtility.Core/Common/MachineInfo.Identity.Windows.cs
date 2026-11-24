using Microsoft.Win32;

using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;

namespace TUtility;

public partial class MachineInfo
{
    /// <summary>注册表提供软件标识，固件与磁盘身份通过一次有期限的 CIM 查询读取。</summary>
    [SupportedOSPlatform("windows")]
    private void LoadWindowsInfo()
    {
        using (var machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
        {
            using var cryptography = machine.OpenSubKey(@"SOFTWARE\Microsoft\Cryptography");
            Guid = cryptography?.GetValue("MachineGuid")?.ToString();
            using var hardware = machine.OpenSubKey(@"SYSTEM\HardwareConfig");
            var configuration = hardware?.GetValue("LastConfig")?.ToString()?.Trim('{', '}').ToUpperInvariant();
            if (!string.IsNullOrWhiteSpace(configuration) && configuration != "FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF") UUID = configuration;
            using var bios = machine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
            Product = bios?.GetValue("SystemProductName")?.ToString();
            Vendor = bios?.GetValue("SystemManufacturer")?.ToString();
            using var cpu = machine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            Processor = cpu?.GetValue("ProcessorNameString")?.ToString();
        }
        const string script = "[Console]::OutputEncoding=[System.Text.UTF8Encoding]::new($false);$ErrorActionPreference='SilentlyContinue';"
            + "$product=Get-CimInstance Win32_ComputerSystemProduct;$os=Get-CimInstance Win32_OperatingSystem;"
            + "$bios=Get-CimInstance Win32_BIOS;$board=Get-CimInstance Win32_BaseBoard;"
            + "$disks=Get-CimInstance Win32_DiskDrive -Filter 'MediaType=\"Fixed hard disk media\"';"
            + "@{UUID=[string]$product.UUID;Product=[string]$product.Name;Vendor=[string]$product.Vendor;"
            + "OSName=[string]$os.Caption;OSVersion=[string]$os.Version;Serial=[string]$bios.SerialNumber;"
            + "Board=[string]$board.SerialNumber;DiskID=[string](($disks.SerialNumber|Sort-Object)-join ',')}|ConvertTo-Json -Compress";
        var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");
        var result = ReadHealthCommandAsync(executable, ["-NoLogo", "-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script))], _stopping.Token).GetAwaiter().GetResult();
        if (result.Output == null || result.Status != HealthReadStatus.Ok) return;
        try
        {
            var values = JsonSerializer.Deserialize(result.Output, MachineInfoJsonSerializerContext.Default.DictionaryStringString);
            if (values == null) return;
            if (string.IsNullOrEmpty(UUID) && values.TryGetValue("UUID", out var uuid) && !string.IsNullOrWhiteSpace(uuid)
                && !uuid.Equals("FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF", StringComparison.OrdinalIgnoreCase)) UUID = uuid;
            if (string.IsNullOrEmpty(Product) && values.TryGetValue("Product", out var product) && !string.IsNullOrWhiteSpace(product)) Product = product;
            if (string.IsNullOrEmpty(Vendor) && values.TryGetValue("Vendor", out var vendor) && !string.IsNullOrWhiteSpace(vendor)) Vendor = vendor;
            if (values.TryGetValue("OSName", out var name) && !string.IsNullOrWhiteSpace(name)) OSName = name.Replace("Microsoft ", "", StringComparison.Ordinal);
            if (values.TryGetValue("OSVersion", out var version) && !string.IsNullOrWhiteSpace(version)) OSVersion = version;
            if (values.TryGetValue("Serial", out var serial) && serial != "System Serial Number") Serial = serial;
            if (values.TryGetValue("Board", out var board)) Board = board;
            if (values.TryGetValue("DiskID", out var disk)) DiskID = disk;
        }
        catch (JsonException) { }
    }
}
