

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;


namespace TUtility;

/// <summary>
/// 通用应用启动配置类。
/// <para>
/// 提供 TUtility 库的基础服务注册和配置，包括日志选项、JWT 选项、Id 生成器选项等。
/// </para>
/// <para>
/// 执行顺序为 int.MaxValue，作为基础配置最先执行。
/// </para>
/// </summary>
[AppStartupOrder(int.MaxValue)]
public class TUtilityStartup : AppStartup
{
    /// <summary>
    /// 获取执行顺序。
    /// </summary>
    public override int Order => int.MaxValue;

    /// <summary>
    /// 配置服务注册。
    /// <para>
    /// 注册以下选项配置：
    /// <list type="bullet">
    ///   <item><description><see cref="LoggerOptions"/>：绑定日志配置并订阅配置变更通知。</description></item>
    ///   <item><description><see cref="JwtOptions"/>：JWT 认证配置选项</description></item>
    ///   <item><description><see cref="IdGeneratorOptions"/>：雪花 ID 生成器配置选项</description></item>
    /// </list>
    /// </para>
    /// </summary>
    /// <param name="services">服务集合。</param>
    public override void ConfigureServices(IServiceCollection services)
    {
        App.Init(services);
        services.AddOptions<LoggerOptions>()
            .Configure<IConfiguration>(BindLoggerOptions)
            .ValidateOnStart();
        services.AddSingleton<IOptionsChangeTokenSource<LoggerOptions>>(static provider =>
            new ConfigurationChangeTokenSource<LoggerOptions>(provider.GetRequiredService<IConfiguration>()));

        services.AddOptions<JwtOptions>()
.BindConfiguration("JwtOptions")
.ValidateOnStart();

        services.AddOptions<IdGeneratorOptions>()
 .BindConfiguration("IdGeneratorOptions")
 .ValidateOnStart();
    }

    /// <summary>将日志配置中的 Info 映射为日志框架的信息级别，并绑定日志选项。</summary>
    /// <remarks>仅在本次绑定中覆盖两个等级值，保留配置源、优先级以及其他字段的绑定规则。</remarks>
    internal static void BindLoggerOptions(LoggerOptions options, IConfiguration configuration)
    {
        var section = configuration.GetSection(nameof(LoggerOptions));
        var fileLevel = section[nameof(LoggerOptions.LogLevel)];
        var consoleLevel = section[nameof(LoggerOptions.ConsoleLogLevel)];
        var fileUsesInfo = fileLevel.AsSpan().Trim().Equals("Info", StringComparison.OrdinalIgnoreCase);
        var consoleUsesInfo = consoleLevel.AsSpan().Trim().Equals("Info", StringComparison.OrdinalIgnoreCase);
        if (!fileUsesInfo && !consoleUsesInfo)
        {
            section.Bind(options);
            return;
        }

        using var effectiveConfiguration = new ConfigurationManager();
        effectiveConfiguration.AddConfiguration(configuration).AddInMemoryCollection(
        [
            new(section.GetSection(nameof(LoggerOptions.LogLevel)).Path, fileUsesInfo ? nameof(LogLevel.Information) : fileLevel),
            new(section.GetSection(nameof(LoggerOptions.ConsoleLogLevel)).Path, consoleUsesInfo ? nameof(LogLevel.Information) : consoleLevel)
        ]);
        effectiveConfiguration.GetSection(section.Path).Bind(options);
    }

    /// <summary>
    /// 配置应用初始化。
    /// <para>
    /// 执行以下初始化操作：
    /// <list type="bullet">
    ///   <item><description>初始化 <see cref="App"/> 根服务提供器</description></item>
    ///   <item><description>配置雪花 ID 生成器</description></item>
    ///   <item><description>设置当前日志选项</description></item>
    ///   <item><description>初始化共享机器信息</description></item>
    /// </list>
    /// </para>
    /// </summary>
    /// <param name="serviceProvider">服务提供器。</param>
    public override void Configure(IServiceProvider serviceProvider)
    {
        App.Init(serviceProvider);
        // 配置雪花Id算法机器码
        YitIdHelper.SetIdGenerator(App.GetRequiredOptions<IdGeneratorOptions>());

        LoggerOptions.SetCurrent(App.GetRequiredOptions<LoggerOptions>());
        _ = MachineInfo.GetCurrent();
    }
}
