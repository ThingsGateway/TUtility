using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using TouchSocket.Core;

using Xunit;

namespace TUtility.Test.TUtilityTest.Logging;

/// <summary>验证通信组件和插件共用调用方管理的日志记录器。</summary>
public sealed class TouchSocketLoggerTests
{
    /// <summary>传输与插件解析到同一个实例，释放组件后记录器仍由调用方持有。</summary>
    [Fact]
    public async Task Setup_UsesConfiguredLoggerForTransportAndPlugins()
    {
        await using var logger = new Loggers("Transport");
        using (var component = new TestComponent())
        {
            await component.SetupAsync(new TouchSocketConfig().ConfigureContainer(
                services => services.AddTouchSocketLogger(logger)));

            Assert.Same(logger, component.Logger);
            Assert.Same(logger, component.ServiceProvider.GetRequiredService<ILogger>());
        }

        Assert.False(logger.DisposedValue);
    }

    /// <summary>使用实际配置和服务作用域建立日志链路。</summary>
    private sealed class TestComponent : SetupConfigObject;
}
