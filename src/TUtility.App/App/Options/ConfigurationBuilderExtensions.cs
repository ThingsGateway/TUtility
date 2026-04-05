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
    /// <param name="directories">目录列表。</param>
    /// <returns>配置构建器。</returns>
    public static IConfigurationBuilder AddJsonDirectories(
        this IConfigurationBuilder builder,
        params string[] directories)
    {

        foreach (var dir in directories)
        {
            var path = string.IsNullOrEmpty(dir)
                ? AppContext.BaseDirectory
                : Path.Combine(AppContext.BaseDirectory, dir);

            if (!Directory.Exists(path))
                continue;

            foreach (var file in Directory.GetFiles(path, "*.json", SearchOption.TopDirectoryOnly).OrderBy(u => Path.GetFileName(u).Length))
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
    public static IHostBuilder AddJsonConfig(this IHostBuilder builder, string jsonConfigDirName = "ConfigurationScanDirectories")
    {
        builder.ConfigureAppConfiguration((context, build) =>
        {
            App.HostingEnvironment = context.HostingEnvironment;

            var configuration = new ConfigurationBuilder()
                .AddJsonFile("appsettings.json", optional: true)
                .Build();

            var dirs = configuration
                .GetSection(jsonConfigDirName)
                .GetChildren()
                .Select(x => x.Value!).OrderBy(u => Path.GetFileName(u).Length)
                .ToArray();

            if (dirs != null)
            {
                build.AddJsonDirectories(dirs);
            }
        });
        return builder;
    }

}
