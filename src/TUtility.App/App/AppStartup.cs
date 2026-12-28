

using Microsoft.Extensions.DependencyInjection;

namespace TUtility;

/// <summary>
/// 应用启动配置基类。
/// <para>
/// 继承此类可实现应用启动时的服务注册和配置初始化。
/// 可执行宿主和定义启动类的项目均引用 TUtility.Generator。宿主自动激活引用的内置模块，
/// 各模块加载时向 <see cref="AppStartupRunner"/> 登记自身工厂。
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
