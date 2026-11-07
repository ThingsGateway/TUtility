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
    /// <summary>
    /// 获取设备信息。用于Xamarin
    /// </summary>
    /// <returns></returns>
    public static IDictionary<String, String?> ReadDeviceInfo()
    {
        var dic = new Dictionary<String, String?>();
        if (!Runtime.Mono) return dic;

        {
            var type = Type.GetType("Android.OS.Build");
            if (type != null)
            {
                foreach (var item in type.GetProperties(BindingFlags.Public | BindingFlags.Static))
                {
                    try
                    {
                        dic[item.Name] = item.GetValue(null) + string.Empty;
                    }
                    catch { }
                }
            }
        }
        {
            var type = Type.GetType("Xamarin.Essentials.DeviceInfo");
            if (type != null)
            {
                foreach (var item in type.GetProperties(BindingFlags.Public | BindingFlags.Static))
                {
                    try
                    {
                        dic[item.Name] = item.GetValue(null) + string.Empty;
                    }
                    catch { }
                }
            }
        }
        {
            var type = Type.GetType("Android.Provider.Settings")?.GetNestedType("Secure");
            if (type != null)
            {
                var data = Type.GetType("Android.App.Application");
                var resolver = data?.GetValueEx(data, "Context")?.GetValueEx(data, "ContentResolver");
                if (resolver != null)
                {
                    const string name = "android_id";
                    dic[name] = type.InvokeEx(type, "GetString", resolver, name) as String;
                }
            }
        }

        return dic;
    }

    /// <summary>
    /// 获取设备电量。用于 Xamarin
    /// </summary>
    /// <returns></returns>
    public static IDictionary<String, Object?> ReadDeviceBattery()
    {
        var dic = new Dictionary<String, Object?>();
        if (!Runtime.Mono) return dic;

        var type = Type.GetType("Xamarin.Essentials.Battery");
        if (type == null) return dic;

        foreach (var item in type.GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            try
            {
                dic[item.Name] = item.GetValue(null);
            }
            catch { }
        }

        return dic;
    }
}
