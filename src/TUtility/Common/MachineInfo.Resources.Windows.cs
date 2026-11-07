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
    #region Windows辅助


    [LibraryImport("Kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    [SecurityCritical]
    private static partial Boolean GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);

    private struct FILETIME
    {
        public UInt32 Low;

        public UInt32 High;

        public FILETIME(Int64 time)
        {
            Low = (UInt32)time;
            High = (UInt32)(time >> 32);
        }

        public Int64 ToLong() => (Int64)(((UInt64)High << 32) | Low);
    }

    /// <summary>主机前一次有效的空闲和总处理器时间，不分配采样对象。</summary>
    private (long IdleTime, long TotalTime)? _systemTime;

    #endregion
}
