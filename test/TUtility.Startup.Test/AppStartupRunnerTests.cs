using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

using TUtility.Analyzers;

using Xunit;

namespace TUtility.Startup.Test;

/// <summary>使用真实生成器和独立加载上下文验证启动步骤、顺序与故障边界。</summary>
public sealed class AppStartupRunnerTests
{
    /// <summary>内置项仅靠项目引用自动登记，外置项只参与选中它的容器，失败项不阻断其他模块。</summary>
    [Fact]
    public void Modules_RegisterOncePerHostAndIsolatePluginFailures()
    {
        var context = new AssemblyLoadContext("StartupTest", isCollectible: true);
        try
        {
            var plugin = CompilePlugin(context);
            RuntimeHelpers.RunModuleConstructor(plugin.ManifestModule.ModuleHandle);
            var builder = Host.CreateApplicationBuilder();
            AppStartupRunner.ConfigureServices(builder.Services, [plugin, plugin]);
            AppStartupRunner.ConfigureServices(builder.Services, [plugin]);
            using var first = builder.Build();

            var other = Host.CreateApplicationBuilder();
            AppStartupRunner.ConfigureServices(other.Services);
            using var second = other.Build();

            Assert.Equal(["priority", "host", "optional=5"], first.Services.GetServices<string>());
            Assert.Equal(["host"], second.Services.GetServices<string>());
            var firstEvents = first.Services.GetRequiredService<List<string>>();
            var secondEvents = second.Services.GetRequiredService<List<string>>();
            Assert.NotSame(firstEvents, secondEvents);
            Assert.Empty(firstEvents);
            Assert.Empty(secondEvents);

            AppStartupRunner.Configure(first.Services);
            Assert.Same(first.Services, App.RootServices);
            Assert.Equal(["priority", "host", "same-instance"], firstEvents);
            Assert.Empty(secondEvents);
            AppStartupRunner.Configure(second.Services);
            Assert.Same(second.Services, App.RootServices);
            Assert.Equal(["host"], secondEvents);
        }
        finally
        {
            App.Init(null);
            context.Unload();
        }
    }

    /// <summary>动态编译的程序集只获得本地启动工厂，宿主和依赖程序集的启动项不会被复制。</summary>
    private static Assembly CompilePlugin(AssemblyLoadContext context)
    {
        var token = TestContext.Current.CancellationToken;
        var tree = CSharpSyntaxTree.ParseText("""
            using Microsoft.Extensions.DependencyInjection;
            using System;
            using System.Collections.Generic;
            using TUtility;

            /// <summary>显式优先级应覆盖实例属性。</summary>
            [AppStartupOrder(30)]
            internal sealed class Priority : AppStartup
            {
                /// <summary>存在特性时不应读取实例的属性。</summary>
                public override int Order => throw new InvalidOperationException("Unexpected order lookup");
                /// <summary>先于宿主模块注册。</summary>
                public override void ConfigureServices(IServiceCollection services) => services.AddSingleton("priority");
                /// <summary>初始化顺序与服务注册一致。</summary>
                public override void Configure(IServiceProvider provider) => provider.GetRequiredService<List<string>>().Add("priority");
            }

            /// <summary>允许通过无实参调用传入声明的默认值。</summary>
            public sealed class Optional(int order = 5) : AppStartup
            {
                /// <summary>保存同一实例的服务注册状态。</summary>
                private bool _registered;
                /// <summary>使用构造函数收到的顺序。</summary>
                public override int Order => order;
                /// <summary>记录实际参数及登记状态。</summary>
                public override void ConfigureServices(IServiceCollection services)
                {
                    _registered = true;
                    services.AddSingleton("optional=" + order);
                }
                /// <summary>让测试识别初始化阶段重新构造的实例。</summary>
                public override void Configure(IServiceProvider provider) =>
                    provider.GetRequiredService<List<string>>().Add(_registered ? "same-instance" : "new-instance");
            }

            /// <summary>缺少必填参数的类型应收到诊断，其他工厂仍然生成。</summary>
            public sealed class Required(int order) : AppStartup
            {
                /// <summary>顺序必须由外界提供。</summary>
                public override int Order => order;
            }

            /// <summary>构造异常只能跳过自身。</summary>
            public sealed class Broken : AppStartup
            {
                /// <summary>模拟实例创建失败。</summary>
                public Broken() => throw new InvalidOperationException("Cannot construct");
                /// <summary>无法创建的实例不参与排序。</summary>
                public override int Order => 0;
            }

            /// <summary>读取优先级出错不能阻断其他项。</summary>
            public sealed class BrokenOrder : AppStartup
            {
                /// <summary>模拟优先级配置损坏。</summary>
                public override int Order => throw new InvalidOperationException("Cannot order");
            }

            /// <summary>已删除的服务要在异常后复原，且当前项不得初始化。</summary>
            public sealed class FailedRegistration : AppStartup
            {
                /// <summary>在宿主完成服务登记后触发。</summary>
                public override int Order => 15;
                /// <summary>模拟会破坏已有服务的失败登记。</summary>
                public override void ConfigureServices(IServiceCollection services)
                {
                    services.Clear();
                    throw new InvalidOperationException("Cannot register");
                }
                /// <summary>登记失败时不应运行。</summary>
                public override void Configure(IServiceProvider provider) => provider.GetRequiredService<List<string>>().Add("unexpected");
            }

            /// <summary>初始化异常不能影响更低优先级的项。</summary>
            public sealed class FailedConfiguration : AppStartup
            {
                /// <summary>在可选参数项之前初始化。</summary>
                public override int Order => 10;
                /// <summary>模拟外置模块初始化失败。</summary>
                public override void Configure(IServiceProvider provider) => throw new InvalidOperationException("Cannot configure");
            }
            """, cancellationToken: token);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Select(static path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("StartupPlugin", [tree], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var driver = CSharpGeneratorDriver.Create(new AppStartupGenerator().AsSourceGenerator());
        driver.RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics, token);
        var invalid = Assert.Single(diagnostics);
        Assert.Equal("TUS001", invalid.Id);
        Assert.Contains("Required", invalid.GetMessage());

        using var stream = new MemoryStream();
        var result = output.Emit(stream, cancellationToken: token);
        Assert.True(result.Success, string.Join(Environment.NewLine, result.Diagnostics));
        stream.Position = 0;
        return context.LoadFromStream(stream);
    }
}
