//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using Microsoft.Extensions.DependencyInjection;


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
    ///   <item><description><see cref="LoggerOptions"/>：日志配置选项</description></item>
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
   .BindConfiguration("LoggerOptions")
   .ValidateOnStart();

        services.AddOptions<JwtOptions>()
.BindConfiguration("JwtOptions")
.ValidateOnStart();

        services.AddOptions<IdGeneratorOptions>()
 .BindConfiguration("IdGeneratorOptions")
 .ValidateOnStart();
    }

    /// <summary>
    /// 配置应用初始化。
    /// <para>
    /// 执行以下初始化操作：
    /// <list type="bullet">
    ///   <item><description>初始化 <see cref="App"/> 根服务提供器</description></item>
    ///   <item><description>配置雪花 ID 生成器</description></item>
    ///   <item><description>设置当前日志选项</description></item>
    ///   <item><description>获取机器信息</description></item>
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
