using Microsoft.Win32;

using System.ComponentModel;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security;

using TouchSocket.Core;

using TUtility.Log;
using TUtility.StringExtension;


namespace TUtility;

public partial class MachineInfo
{
    private void LoadLinuxInfo()
    {
        var str = GetLinuxName();
        if (!string.IsNullOrEmpty(str)) OSName = str;

        var device = ReadDeviceInfo();

        if (device.TryGetValue("Platform", out str))
            OSName = str;
        if (device.TryGetValue("Version", out str))
            OSVersion = str;

        // 树莓派的Hardware无法区分P0/P4
        var dic = ReadInfo("/proc/cpuinfo");
        if (dic != null)
        {
            if (dic.TryGetValue("Hardware", out str) ||
                dic.TryGetValue("cpu model", out str) ||
                dic.TryGetValue("model name", out str))
            {
                Processor = str?.TrimStart("vendor ");
            }

            if (device.TryGetValue("Product", out str))
                Product = str;
            else if (dic.TryGetValue("Model", out str))
                Product = str;

            if (dic.TryGetValue("vendor_id", out str))
                Vendor = str;

            //if (device.TryGetValue("Fingerprint", out str) && !string.IsNullOrEmpty(str))
            //    CpuID = str;
            if (dic.TryGetValue("Serial", out str) && !string.IsNullOrEmpty(str) && !string.IsNullOrEmpty(str.Trim('0')))
                UUID = str;
        }

        var mid = "/etc/machine-id";
        if (!File.Exists(mid)) mid = "/var/lib/dbus/machine-id";
        if (TryRead(mid, out var value))
            Guid = value;
        else if (device.TryGetValue("android_id", out str) && !string.IsNullOrEmpty(str) && str != "unknown")
            Guid = str;
        //else if (android.TryGetValue("Id", out str))
        //    Guid = str;

        // DMI信息位于 /sys/class/dmi/id/ 目录，可以直接读取，不需要执行dmidecode命令
        var uuid = string.Empty;
        var file = "/sys/class/dmi/id/product_uuid";
        if (!File.Exists(file)) file = "/etc/uuid";
        if (!File.Exists(file)) file = "/proc/serial_num";  // miui12支持/proc/serial_num
        if (TryRead(file, out value))
            uuid = value;
        else if (device.TryGetValue("Serial", out str) && str != "unknown")
            uuid = str;
        if (!string.IsNullOrEmpty(uuid)) UUID = uuid;

        // 从release文件读取产品
        var prd = GetProductByRelease();
        if (!string.IsNullOrEmpty(prd)) Product = prd;

        if (string.IsNullOrEmpty(prd) && TryRead("/sys/class/dmi/id/product_name", out var product_name))
        {
            Product = product_name;

            // 增加制造商。如 Tencent Cloud，它的产品名只有 CVM。阿里云产品名 Alibaba Cloud ECS
            if (TryRead("/sys/class/dmi/id/sys_vendor", out var vendor) && !string.IsNullOrEmpty(vendor))
            {
                Vendor = vendor;

                if (!string.IsNullOrEmpty(product_name) && !product_name.Contains(vendor))
                {
                    // 红帽KVM太流行，细化处理
                    if (product_name == "KVM" && vendor == "Red Hat" &&
                        TryRead("/sys/class/dmi/id/product_version", out var ver) && !string.IsNullOrEmpty(ver))
                    {
                        var p = ver.IndexOf('(');
                        if (p > 0) ver = ver[..p].Trim();
                        Product = ver;
                    }
                }
            }
        }

        file = "/sys/class/dmi/id/product_serial";
        if (TryRead(file, out value)) Serial = value;

        // 在DMI信息内，没有太好的BoardID取值
        file = "/sys/class/dmi/id/product_sku";
        if (TryRead(file, out value) && !string.IsNullOrEmpty(value))
        {
            Board = value;
        }
        else
        {
            file = "/sys/class/dmi/id/product_family";
            if (TryRead(file, out value)) Board = value;
        }

        var disks = GetFiles("/dev/disk/by-id", true);
        if (disks.Count == 0) disks = GetFiles("/dev/disk/by-uuid", false);
        if (disks.Count > 0) DiskID = disks.Where(e => !string.IsNullOrEmpty(e)).Join(",");

        // 从*-release文件读取产品信息，具有更高优先级
        file = "/etc/os-release";
        if (TryRead(file, out value))
        {
            var dic2 = value.SplitAsDictionary("=", Environment.NewLine, true);

            if (dic2.TryGetValue("Vendor", out str)) Vendor = str;
            if (dic2.TryGetValue("Product", out str)) Product = str;
            if (dic2.TryGetValue("Serial", out str)) Serial = str;
            if (dic2.TryGetValue("Board", out str)) Board = str;
        }
    }

    /// <summary>优先读取发行版名称；缺少标准名称时通过有三秒期限的系统命令补充。</summary>
    /// <returns></returns>
    public static String? GetLinuxName()
    {
        const string fr = "/etc/redhat-release";
        if (TryRead(fr, out var value)) return value;

        const string dr = "/etc/debian-release";
        if (TryRead(dr, out value)) return value;

        const string sr = "/etc/os-release";
        if (TryRead(sr, out value) && value.SplitAsDictionary("=", "\n", true).TryGetValue("PRETTY_NAME", out var name)
            && !string.IsNullOrWhiteSpace(name)) return name.Trim();

        var uname = ProcessHelper.Execute("uname", "-sr", 3_000, false)?.Trim();
        if (!String.IsNullOrEmpty(uname))
        {
            // 支持Android系统名
            var ss = uname.Split('-');
            foreach (var item in ss)
            {
                if (!string.IsNullOrEmpty(item) && item.StartsWithIgnoreCase("Android")) return item;
            }

            return uname;
        }

        return null;
    }

    private static String? GetProductByRelease()
    {
        var di = new DirectoryInfo("/etc/");
        if (!di.Exists) return null;

        foreach (var fi in di.GetFiles("*-release"))
        {
            if (!fi.Name.EqualIgnoreCase("redhat-release", "debian-release", "os-release", "system-release"))
            {
                var dic = File.ReadAllText(fi.FullName).SplitAsDictionary("=", "\n", true);
                if (dic.TryGetValue("BOARD", out var str)) return str;
                if (dic.TryGetValue("BOARD_NAME", out str)) return str;
            }
        }

        return null;
    }
}
