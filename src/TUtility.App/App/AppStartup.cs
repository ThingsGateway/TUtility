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
/// 应用启动配置基类。
/// <para>
/// 继承此类可实现应用启动时的服务注册和配置初始化。
/// 源生成器会自动扫描所有继承此类的非抽象类，并生成 <c>AppStartupRunner</c> 类来统一执行初始化。
/// </para>
/// <para>
/// 执行顺序通过 <see cref="Order"/> 属性或 <see cref="AppStartupOrderAttribute"/> 特性指定，
/// 值越大越先执行。
/// </para>
/// </summary>
/// <example>
/// <code>
/// [AppStartupOrder(100)]
/// public class MyStartup : AppStartup
/// {
///     public override int Order => 100;
///     
///     public override void ConfigureServices(IServiceCollection services)
///     {
///         services.AddSingleton&lt;IMyService, MyService&gt;();
///     }
///     
///     public override void Configure(IServiceProvider serviceProvider)
///     {
///         var myService = serviceProvider.GetRequiredService&lt;IMyService&gt;();
///         myService.Initialize();
///     }
/// }
/// </code>
/// </example>
public abstract class AppStartup
{
    /// <summary>
    /// 获取执行顺序。
    /// <para>值越大越先执行，默认应由子类重写此属性提供具体值。</para>
    /// </summary>
    public abstract int Order { get; }

    /// <summary>
    /// 配置服务注册。
    /// <para>
    /// 在此方法中注册应用程序所需的服务到 <paramref name="services"/> 集合中。
    /// 此方法在应用启动时按 <see cref="Order"/> 顺序执行。
    /// </para>
    /// </summary>
    /// <param name="services">服务集合，用于注册依赖注入服务。</param>
    public virtual void ConfigureServices(IServiceCollection services) { }

    /// <summary>
    /// 配置应用初始化。
    /// <para>
    /// 在此方法中执行应用程序启动后的初始化操作，例如获取已注册的服务并进行配置。
    /// 此方法在服务提供器构建完成后按 <see cref="Order"/> 顺序执行。
    /// </para>
    /// </summary>
    /// <param name="serviceProvider">服务提供器，用于获取已注册的服务。</param>
    public virtual void Configure(IServiceProvider serviceProvider) { }
}
