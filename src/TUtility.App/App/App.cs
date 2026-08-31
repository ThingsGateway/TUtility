using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using System.Reflection;

using TUtility.Log;

namespace TUtility
{
    /// <summary>
    /// 提供应用级服务访问、程序集扫描和退出回调注册等公共能力。
    /// </summary>
    public static class App
    {
        /// <summary>
        /// 从指定服务提供器中获取必需的强类型配置选项。
        /// </summary>
        /// <typeparam name="TOptions">强类型选项类型。</typeparam>
        /// <param name="serviceProvider">服务提供器。为空时使用 <see cref="RootServices"/>。</param>
        /// <returns>解析得到的配置选项实例。</returns>
        public static TOptions GetRequiredOptions<TOptions>(IServiceProvider? serviceProvider = default)
            where TOptions : class, new()
        {
            return GetRequiredService<IOptions<TOptions>>(serviceProvider ?? RootServices ?? throw new NullReferenceException(nameof(RootServices))).Value;
        }
        /// <summary>
        /// 从指定服务提供器中获取强类型配置选项。
        /// </summary>
        /// <typeparam name="TOptions">强类型选项类型。</typeparam>
        /// <param name="serviceProvider">服务提供器。为空时使用 <see cref="RootServices"/>。</param>
        /// <returns>解析得到的配置选项实例；如果未注册则返回 <see langword="null"/>。</returns>
        public static TOptions? GetOptions<TOptions>(IServiceProvider? serviceProvider = default)
            where TOptions : class, new()
        {
            return GetService<IOptions<TOptions>>(serviceProvider ?? RootServices)?.Value;
        }
        /// <summary>
        /// 从指定服务提供器中获取服务实例。
        /// </summary>
        /// <param name="type">服务类型。</param>
        /// <param name="serviceProvider">服务提供器。为空时使用 <see cref="RootServices"/>。</param>
        /// <returns>获取到的服务实例；如果未注册则返回 <see langword="null"/>。</returns>
        public static object? GetService(Type type, IServiceProvider? serviceProvider = default)
        {
            return serviceProvider == null ? RootServices == null ? throw new NullReferenceException(nameof(RootServices)) : RootServices.GetService(type) : serviceProvider.GetService(type);
        }

        /// <summary>
        /// 从指定服务提供器中获取服务实例。
        /// </summary>
        /// <typeparam name="TService">服务类型。</typeparam>
        /// <param name="serviceProvider">服务提供器。为空时使用 <see cref="RootServices"/>。</param>
        /// <returns>获取到的服务实例；如果未注册则返回 <see langword="null"/>。</returns>
        public static TService? GetService<TService>(IServiceProvider? serviceProvider = default)
            where TService : class
        {
            return GetService(typeof(TService), serviceProvider) as TService;
        }
        /// <summary>
        /// 从指定服务提供器中获取必需的服务实例。
        /// </summary>
        /// <param name="type">服务类型。</param>
        /// <param name="serviceProvider">服务提供器。为空时使用 <see cref="RootServices"/>。</param>
        /// <returns>获取到的服务实例。</returns>
        public static object GetRequiredService(Type type, IServiceProvider? serviceProvider = default)
        {
            return serviceProvider == null ? RootServices == null ? throw new NullReferenceException(nameof(RootServices)) : RootServices.GetRequiredService(type) : serviceProvider.GetRequiredService(type);
        }

        /// <summary>
        /// 从指定服务提供器中获取必需的服务实例。
        /// </summary>
        /// <typeparam name="TService">服务类型。</typeparam>
        /// <param name="serviceProvider">服务提供器。为空时使用 <see cref="RootServices"/>。</param>
        /// <returns>获取到的服务实例。</returns>
        public static TService GetRequiredService<TService>(IServiceProvider serviceProvider = default)
            where TService : class
        {
            return (TService)GetRequiredService(typeof(TService), serviceProvider);
        }
        internal static void Init(IServiceCollection services)
        {
            RootServiceCollection = services;
        }
        /// <summary>
        /// 初始化应用根服务并注册应用停止回调。
        /// </summary>
        /// <param name="serviceProvider">应用根服务提供器；为空时清除当前根服务且不注册停止回调。</param>
        public static void Init(IServiceProvider? serviceProvider)
        {
            RootServices = serviceProvider!;
            _hostApplicationLifetime = null;
            if (serviceProvider == null)
                return;

            HostApplicationLifetime.ApplicationStopping.Register(OnExit);
        }

        #region 退出事件
        private static readonly List<Action> _exitCallbacks = [];
        private static int _exited;

        /// <summary>注册应用退出事件。仅执行一次</summary>
        /// <param name="onExit">回调函数</param>
        public static void RegisterExit(Action onExit) => _exitCallbacks.Add(onExit);

        private static void OnExit()
        {
            // 只执行一次
            if (Interlocked.Increment(ref _exited) > 1) return;

            foreach (var exitCallback in _exitCallbacks)
            {
                try
                {
                    exitCallback();
                }
                catch (Exception ex)
                {
                    XTrace.WriteException(ex);
                }
            }
        }
        #endregion



        /// <summary>
        /// 获取当前应用的根服务提供器。
        /// </summary>
        public static IServiceProvider RootServices { get; private set; }

        private static IHostApplicationLifetime _hostApplicationLifetime;
        /// <summary>
        /// 获取应用生命周期管理服务。
        /// </summary>
        public static IHostApplicationLifetime HostApplicationLifetime
        {
            get
            {
                if ((_hostApplicationLifetime == null))
                {
                    _hostApplicationLifetime = RootServices.GetRequiredService<IHostApplicationLifetime>();
                }
                return _hostApplicationLifetime;
            }
        }
        private static IEnumerable<Assembly> CurrentAssemblies
        {
            get
            {
                while (true)
                {
                    foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
                        yield return assembly;
                    yield break; // 确保一次遍历结束
                }
            }
        }

        /// <summary>
        /// 获取或设置当前应用扫描后得到的有效类型集合。
        /// </summary>
        public static IEnumerable<Type?> EffectiveTypes { get; set; }

        /// <summary>
        /// HostingEnvironment
        /// </summary>
        public static IHostEnvironment HostingEnvironment { get; internal set; }

        /// <summary>
        /// 获取或设置当前应用的根服务集合。
        /// </summary>
        public static IServiceCollection RootServiceCollection { get; private set; }

        /// <summary>
        /// 获取当前应用可用于扫描的有效程序集集合。
        /// </summary>
        /// <returns>去重后的有效程序集集合。</returns>
        /// <remarks>动态代理程序集不承载应用插件，其未完成类型也不能参与导出类型扫描。</remarks>
        public static IEnumerable<Assembly> GetAssemblies()
        {
            // 获取入口程序集
            var entryAssembly = Assembly.GetEntryAssembly()!;

            IEnumerable<Assembly> externalAssemblies = Array.Empty<Assembly>();

            IEnumerable<Assembly> fixedSingleFileAssemblies = new[] { entryAssembly };

            // 通过 AppDomain.CurrentDomain 扫描，默认为延迟加载，正常只能扫描到 此程序集 和 入口程序集（启动层）
            var scanAssemblies = CurrentAssemblies
                                     .Where(assembly =>
                                             !assembly.IsDynamic
                                             &&
                                             // 排除 System，Microsoft，netstandard 开头的程序集
                                             !assembly.FullName.StartsWith(nameof(System))
                                             && !assembly.FullName.StartsWith(nameof(Microsoft))
                                             && !assembly.FullName.StartsWith("netstandard"))
                                     .Concat(fixedSingleFileAssemblies)
                                     .Distinct();

            return scanAssemblies.Distinct();
        }


    }
}
