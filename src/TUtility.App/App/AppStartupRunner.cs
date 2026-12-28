using Microsoft.Extensions.DependencyInjection;

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace TUtility;

/// <summary>接收模块自行登记的启动工厂，为每个宿主独立创建、排序和初始化启动项。</summary>
public static class AppStartupRunner
{
    /// <summary>工厂可引用所属类型，弱键确保卸载独立模块时不被全局登记表持有。</summary>
    private static readonly ConditionalWeakTable<Type, Registration> _registrations = new();

    /// <summary>登记当前类型的创建方法，模块初始化时不执行构造函数或读取配置。</summary>
    /// <typeparam name="TStartup">当前模块中可无实参构造的具体启动类型。</typeparam>
    /// <param name="factory">每个宿主单独使用的实例工厂。</param>
    /// <param name="order">特性声明的优先级，未指定时读取实例的顺序。</param>
    public static void Register<TStartup>(Func<TStartup> factory, int? order = null) where TStartup : AppStartup
    {
        ArgumentNullException.ThrowIfNull(factory);
        _registrations.TryAdd(typeof(TStartup), new Registration(factory, order));
    }

    /// <summary>按优先级从高到低注册默认加载上下文中已登记的模块。</summary>
    /// <param name="services">正在构建的宿主容器。</param>
    public static void ConfigureServices(IServiceCollection services) => ConfigureServices(services, []);

    /// <summary>按统一顺序注册内置模块与宿主选定的外置插件。外置项失败时恢复服务集合，跳过该项的初始化。</summary>
    /// <param name="services">正在构建的宿主容器。</param>
    /// <param name="plugins">允许参与本次启动的独立程序集，其他加载上下文中的脚本不参与启动。</param>
    public static void ConfigureServices(IServiceCollection services, IReadOnlyCollection<Assembly> plugins)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(plugins);
        if (services.Any(static descriptor => descriptor.ServiceType == typeof(StartupPlan))) return;

        var entries = new List<(AppStartup Instance, int Order, bool External)>();
        foreach (var (type, registration) in _registrations.ToArray())
        {
            var external = AssemblyLoadContext.GetLoadContext(type.Assembly) != AssemblyLoadContext.Default;
            if (external && !plugins.Contains(type.Assembly)) continue;
            try
            {
                var instance = registration.Factory();
                entries.Add((instance, registration.Order ?? instance.Order, external));
            }
            catch (Exception ex) when (external)
            {
                Console.Error.WriteLine($"[PluginStartup] Cannot create or order '{type.AssemblyQualifiedName}': {ex}");
            }
        }

        var configured = new List<(AppStartup Instance, bool External)>(entries.Count);
        foreach (var entry in entries.OrderByDescending(static item => item.Order)
            .ThenBy(static item => item.Instance.GetType().FullName, StringComparer.Ordinal)
            .ThenBy(static item => item.Instance.GetType().Assembly.FullName, StringComparer.Ordinal))
        {
            var previous = entry.External ? services.ToArray() : null;
            try
            {
                entry.Instance.ConfigureServices(services);
                configured.Add((entry.Instance, entry.External));
            }
            catch (Exception ex) when (previous != null)
            {
                services.Clear();
                foreach (var descriptor in previous)
                    services.Add(descriptor);
                Console.Error.WriteLine($"[PluginStartup] Service registration failed for '{entry.Instance.GetType().AssemblyQualifiedName}': {ex}");
            }
        }
        services.AddSingleton(new StartupPlan(configured));
    }

    /// <summary>使用本宿主成功注册服务的同一批实例进行初始化，外置项异常不阻断后续模块。</summary>
    /// <param name="serviceProvider">由已注册服务构建的根服务提供器。</param>
    public static void Configure(IServiceProvider serviceProvider)
    {
        var plan = serviceProvider.GetRequiredService<StartupPlan>();
        foreach (var (instance, external) in plan.Entries)
        {
            try { instance.Configure(serviceProvider); }
            catch (Exception ex) when (external)
            {
                Console.Error.WriteLine($"[PluginStartup] Configuration failed for '{instance.GetType().AssemblyQualifiedName}': {ex}");
            }
        }
    }

    /// <summary>保存创建方法与编译期显式声明的优先级。</summary>
    private sealed record Registration(Func<AppStartup> Factory, int? Order);

    /// <summary>容器内保存注册成功的实例及其失败处理范围，后续模块加载不改变本次顺序。</summary>
    private sealed record StartupPlan(IReadOnlyList<(AppStartup Instance, bool External)> Entries);
}
