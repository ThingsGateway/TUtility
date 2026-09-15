namespace TUtility;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

/// <summary>
/// 配置构建器扩展类。
/// </summary>
public static class ConfigurationBuilderExtensions
{
    /// <summary>
    /// 添加 JSON 目录中的所有配置文件。
    /// </summary>
    /// <param name="builder">配置构建器。</param>
    /// <param name="environmentName">当前环境名称。</param>
    /// <param name="directories">目录列表。</param>
    /// <returns>配置构建器。</returns>
    public static IConfigurationBuilder AddJsonDirectories(
        this IConfigurationBuilder builder,
        string environmentName,
        params string[] directories)
    {
        foreach (var dir in directories)
        {
            var path = string.IsNullOrEmpty(dir)
                ? AppContext.BaseDirectory
                : Path.Combine(AppContext.BaseDirectory, dir);

            if (!Directory.Exists(path))
                continue;

            var files = Directory.GetFiles(path, "*.json", SearchOption.TopDirectoryOnly);

            // 先加载基础文件（排除环境文件）
            foreach (var file in files.Where(f =>
                         !Path.GetFileNameWithoutExtension(f).Contains('.')))
            {
                builder.AddJsonFile(file, optional: true, reloadOnChange: true);
            }

            // 再加载当前环境文件
            foreach (var file in files.Where(f =>
                         Path.GetFileName(f).EndsWith($".{environmentName}.json", StringComparison.OrdinalIgnoreCase)))
            {
                builder.AddJsonFile(file, optional: true, reloadOnChange: true);
            }
        }

        return builder;
    }


    /// <summary>
    /// 构建主机配置，添加 JSON 目录中的所有配置文件。
    /// </summary>
    /// <param name="builder">主机构建器。</param>
    /// <param name="jsonConfigDirName">json额外配置目录。</param>
    /// <remarks>目录扫描的 JSON 在默认提供器之后注册，必须在末尾补回环境变量提供器，保持 .NET 约定的“环境变量优先于 JSON 文件”覆盖顺序，部署才能用环境变量临时覆盖扫描目录中的配置。</remarks>
    public static IHostBuilder AddJsonConfig(this IHostBuilder builder, string jsonConfigDirName = "ConfigurationScanDirectories")
    {
        builder.ConfigureAppConfiguration((context, configBuilder) =>
        {
            App.HostingEnvironment = context.HostingEnvironment;

            var configuration = new ConfigurationBuilder()
                .AddJsonFile("appsettings.json", optional: true)
                .Build();

            var dirs = configuration
                .GetSection(jsonConfigDirName)
                .GetChildren()
                .Select(child => child.Value!).OrderBy(dir => Path.GetFileName(dir).Length)
                .ToArray();

            if (dirs != null)
            {
                configBuilder.AddJsonDirectories(App.HostingEnvironment.EnvironmentName, dirs);
            }

            configBuilder.AddEnvironmentVariables();
        });
        return builder;
    }

}
