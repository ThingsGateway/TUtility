using Microsoft.Win32.SafeHandles;

using System.Runtime.InteropServices;

namespace TUtility;

/// <summary>系统磁盘计数器查询归属服务实例，关闭时一并释放其全部计数器。</summary>
internal sealed class PdhQueryHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    /// <summary>由原生查询接口填充句柄。</summary>
    public PdhQueryHandle() : base(true) { }
    /// <summary>安全句柄保证正在执行的读取结束前不会释放原生查询。</summary>
    protected override bool ReleaseHandle() => PdhCloseQuery(handle) == 0;
    /// <summary>关闭查询及所有关联计数器。</summary>
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);
}
