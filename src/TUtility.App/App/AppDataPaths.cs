namespace TUtility;

/// <summary>固定宿主可写数据根目录，使共享程序目录与实例数据目录各自独立。</summary>
public static class AppDataPaths
{
    /// <summary>在宿主初始化前默认使用程序目录，初始化后所有实例数据均相对此目录解析。</summary>
    public static string RootDirectory { get; private set; } = AppContext.BaseDirectory;

    /// <summary>在加载配置、插件和日志前确定数据目录，并为第三方相对路径设置进程工作目录。</summary>
    public static void Initialize(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        var root = Path.GetFullPath(directory, AppContext.BaseDirectory);
        Directory.CreateDirectory(root);
        Directory.SetCurrentDirectory(root);
        RootDirectory = root;
    }
}
