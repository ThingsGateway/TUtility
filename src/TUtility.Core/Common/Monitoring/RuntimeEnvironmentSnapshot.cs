namespace TUtility;

/// <summary>允许在监控页面展示的运行环境，不包含路径、命令行或环境变量。</summary>
public sealed class RuntimeEnvironmentSnapshot
{
    /// <summary>运行时框架描述。</summary>
    public string Framework { get; init; } = string.Empty;
    /// <summary>运行时版本。</summary>
    public string RuntimeVersion { get; init; } = string.Empty;
    /// <summary>操作系统描述。</summary>
    public string OperatingSystem { get; init; } = string.Empty;
    /// <summary>操作系统处理器架构。</summary>
    public string OsArchitecture { get; init; } = string.Empty;
    /// <summary>宿主进程处理器架构。</summary>
    public string ProcessArchitecture { get; init; } = string.Empty;
    /// <summary>进程可用逻辑处理器数量，不代表回收器堆数量。</summary>
    public int ProcessorCount { get; init; }
    /// <summary>是否使用服务器回收器。</summary>
    public bool ServerGc { get; init; }
    /// <summary>运行时是否允许动态代码。</summary>
    public bool DynamicCodeSupported { get; init; }
    /// <summary>运行时回收器的配置键值，仅返回数值和布尔配置。</summary>
    public Dictionary<string, string> GcConfiguration { get; init; } = new();
}
