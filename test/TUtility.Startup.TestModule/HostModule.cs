using Microsoft.Extensions.DependencyInjection;

namespace TUtility.Startup.TestModule;

/// <summary>仅靠项目引用进入宿主，内部启动类没有可由宿主手动调用的公开入口。</summary>
internal sealed class HostModule : AppStartup
{
    /// <summary>每个宿主应取得不同的实例。</summary>
    private readonly List<string> _events = [];

    /// <summary>让外置项分别排在当前模块之前和之后。</summary>
    public override int Order => 20;

    /// <summary>由模块提供事件记录，让宿主通过共享服务观察初始化结果。</summary>
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton(_events);
        services.AddSingleton("host");
    }

    /// <summary>只写入注册时持有的事件记录，重复构造会丢失这一步。</summary>
    public override void Configure(IServiceProvider serviceProvider) => _events.Add("host");
}
