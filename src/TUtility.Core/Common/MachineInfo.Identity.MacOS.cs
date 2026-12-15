using TUtility.StringExtension;


namespace TUtility;

public partial class MachineInfo
{
    /// <summary>按顺序读取系统、硬件和磁盘标识，等待每个查询退出再使用对应字段。</summary>
    private void LoadMacInfo()
    {
        var dic = ReadCommand("sw_vers");
        if (dic != null)
        {
            if (dic.TryGetValue("ProductName", out var str)) OSName = str;
            if (dic.TryGetValue("productVersion", out str)) OSVersion = str;
        }

        dic = ReadCommand("system_profiler", "SPHardwareDataType");
        if (dic != null)
        {
            //if (dic2.TryGetValue("Model Name", out str)) Product = str;
            if (dic.TryGetValue("Model Identifier", out var str)) Product = str;
            if (dic.TryGetValue("Processor Name", out str)) Processor = str;
            if (dic.TryGetValue("Memory", out str)) Memory = (UInt64)str.TrimEnd("GB").Trim().ToLong() * 1024;
            if (dic.TryGetValue("Serial Number (system)", out str)) Serial = str;
            if (dic.TryGetValue("Hardware UUID", out str)) UUID = str;
            if (dic.TryGetValue("Processor Name", out str)) Processor = str;
        }

        if (string.IsNullOrEmpty(Vendor)) Vendor = "Apple";

        dic = ReadCommand("diskutil", "info disk1");
        if (dic != null)
        {
            if (dic.TryGetValue("Disk / Partition UUID", out var str)) DiskID = str;
        }
    }

    /// <summary>系统身份命令限定三秒，输出按键值读取且不保留子进程。</summary>
    private IDictionary<string, string>? ReadCommand(string command, string? arguments = null)
    {
        var text = ProcessHelper.Execute(command, arguments, 3_000, false, null, _stopping.Token);
        return string.IsNullOrEmpty(text) ? null : text.SplitAsDictionary(":", "\n", true);
    }
}
