using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Hosting;

using Xunit;

namespace TUtility.Test.CommonTest;

/// <summary>
/// 验证 AddJsonConfig 的配置覆盖顺序：目录扫描的 JSON 文件之后仍注册环境变量提供器，
/// 保持 .NET 约定的“环境变量优先于 JSON 文件”，部署才能用环境变量临时覆盖扫描目录中的配置
/// （多联机演示启动器用 MultiSplit__BillingIntervalSeconds 覆盖计费周期依赖该顺序）。
/// </summary>
public sealed class ConfigurationBuilderExtensionsTests : IDisposable
{
    /// <summary>隔离的宿主内容根目录，避免读取到测试输出目录中的任何真实配置文件。</summary>
    private readonly string _contentRoot = Path.Combine(Path.GetTempPath(), "tutility-jsonconfig-" + Guid.NewGuid().ToString("N"));

    /// <summary>以真实默认宿主执行 AddJsonConfig 并捕获最终配置根，验证与生产一致的提供器注册结果。</summary>
    private async Task<IConfigurationRoot> BuildConfigurationRootAsync(string[]? arguments = null)
    {
        Directory.CreateDirectory(_contentRoot);
        IConfigurationRoot? captured = null;
        using var host = Host.CreateDefaultBuilder(arguments)
            .UseContentRoot(_contentRoot)
            .AddJsonConfig()
            .ConfigureServices((context, _) => captured = context.Configuration as IConfigurationRoot)
            .Build();
        await host.StartAsync();
        return captured ?? throw new InvalidOperationException("宿主未捕获到最终配置根。");
    }

    /// <summary>
    /// 最终配置中环境变量提供器必须注册在全部 JSON 文件提供器之后；.NET 配置按后注册者优先，
    /// 该顺序是环境变量覆盖扫描目录 JSON 的充分条件，缺失或前置都会让 JSON 静默盖回部署覆盖值。
    /// </summary>
    [Fact]
    public async Task AddJsonConfig_RegistersEnvironmentVariablesAfterScannedJson()
    {
        var root = await BuildConfigurationRootAsync();
        var providers = root.Providers.ToArray();
        var lastJson = providers.Select((provider, index) => (provider, index))
            .Last(item => item.provider is FileConfigurationProvider).index;
        var environmentIndexes = providers.Select((provider, index) => (provider, index))
            .Where(item => item.provider is EnvironmentVariablesConfigurationProvider).ToArray();
        Assert.NotEmpty(environmentIndexes);
        Assert.All(environmentIndexes, item => Assert.True(item.index > lastJson,
            $"环境变量提供器（位置 {item.index}）必须晚于最后一个 JSON 提供器（位置 {lastJson}）。"));
    }

    /// <summary>额外目录按宿主内容根读取，文件、环境变量和命令行按部署优先级生效。</summary>
    [Theory]
    [InlineData(false, false, "file")]
    [InlineData(true, false, "environment")]
    [InlineData(true, true, "command")]
    public async Task AddJsonConfig_PreservesHostRootAndOverridePriority(bool useEnvironment, bool useCommand, string expected)
    {
        var key = "ConfigurationProbe" + Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(Path.Combine(_contentRoot, "Configuration"));
        File.WriteAllText(Path.Combine(_contentRoot, "appsettings.json"), """{"ConfigurationScanDirectories":["Configuration"]}""");
        File.WriteAllText(Path.Combine(_contentRoot, "Configuration", "Probe.json"), "{\"" + key + "\":\"file\"}");
        var previous = Environment.GetEnvironmentVariable(key);
        try
        {
            if (useEnvironment) Environment.SetEnvironmentVariable(key, "environment");
            var root = await BuildConfigurationRootAsync(useCommand ? ["--" + key, "command"] : []);
            Assert.Equal(expected, root[key]);
        }
        finally { Environment.SetEnvironmentVariable(key, previous); }
    }

    /// <summary>清理临时内容根目录，避免测试残留。</summary>
    public void Dispose()
    {
        try { Directory.Delete(_contentRoot, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        GC.SuppressFinalize(this);
    }
}
