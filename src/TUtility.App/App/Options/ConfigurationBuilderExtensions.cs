namespace TUtility;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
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
                ? AppDataPaths.RootDirectory
                : Path.Combine(AppDataPaths.RootDirectory, dir);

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
    /// <remarks>额外 JSON 插入默认环境变量提供器之前，保留宿主内容根及文件、环境变量、命令行的覆盖顺序。</remarks>
    public static IHostBuilder AddJsonConfig(this IHostBuilder builder, string jsonConfigDirName = "ConfigurationScanDirectories")
    {
        builder.ConfigureAppConfiguration((context, configBuilder) =>
        {
            App.HostingEnvironment = context.HostingEnvironment;

            var configuration = configBuilder.Build();
            using var configurationScope = configuration as IDisposable;

            var dirs = configuration
                .GetSection(jsonConfigDirName)
                .GetChildren()
                .Select(child => Path.GetFullPath(child.Value!, context.HostingEnvironment.ContentRootPath)).OrderBy(dir => Path.GetFileName(dir).Length)
                .ToArray();

            if (dirs != null)
            {
                var jsonBuilder = new ConfigurationBuilder().AddJsonDirectories(App.HostingEnvironment.EnvironmentName, dirs);
                var insertionIndex = configBuilder.Sources.ToList().FindIndex(source => source is EnvironmentVariablesConfigurationSource);
                if (insertionIndex < 0)
                {
                    insertionIndex = configBuilder.Sources.Count;
                    configBuilder.AddEnvironmentVariables();
                }
                foreach (var source in jsonBuilder.Sources)
                    configBuilder.Sources.Insert(insertionIndex++, source);
            }
        });
        return builder;
    }

}
