using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace TUtility.Analyzers;

/// <summary>仅为本程序集声明的启动项生成工厂，模块加载时登记，容器初始化时再创建实例。</summary>
[Generator]
public sealed class AppStartupGenerator : IIncrementalGenerator
{
    /// <summary>无法由模块直接创建的启动项不应阻断同一程序集的其他注册。</summary>
    private static readonly DiagnosticDescriptor _invalidConstructor = new(
        "TUS001", "Startup cannot be registered",
        "Startup '{0}' must be accessible in its module and callable without arguments",
        "Usage", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    /// <summary>本地声明决定模块登记哪些工厂，可执行项目的编译引用决定需要激活哪些模块。</summary>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var startups = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is ClassDeclarationSyntax { BaseList: not null },
            static (syntax, token) => GetStartup(syntax, token))
            .Where(static item => item.HasValue)
            .Select(static (item, _) => item!.Value);

        var assemblyName = context.CompilationProvider.Select(static (compilation, _) => compilation.AssemblyName ?? string.Empty);
        context.RegisterSourceOutput(startups.Collect().Combine(assemblyName),
            static (output, input) => GenerateModule(output, input.Left, input.Right));

        var references = context.CompilationProvider.Select(static (compilation, token) => GetModuleReferences(compilation, token));
        context.RegisterSourceOutput(references, static (output, source) =>
        {
            if (source != null) output.AddSource("AppStartupReferences.g.cs", source);
        });
    }

    /// <summary>按程序集名生成可从引用程序集访问的唯一标记，转义标点及下划线以区分点号和同名分隔符。</summary>
    private static string GetModuleName(string assemblyName)
    {
        var name = new StringBuilder("AppStartupModule_");
        foreach (var character in assemblyName)
        {
            if (character is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9')
                name.Append(character);
            else
                name.Append('_').Append(((int)character).ToString("X4", CultureInfo.InvariantCulture));
        }
        return name.ToString();
    }

    /// <summary>仅查询约定的模块标记。保留静态类型引用，使未直接使用业务类型的项目在裁剪后仍会运行初始化器。</summary>
    private static string? GetModuleReferences(Compilation compilation, CancellationToken token)
    {
        if (compilation.Options.OutputKind is not (OutputKind.ConsoleApplication or OutputKind.WindowsApplication or OutputKind.WindowsRuntimeApplication))
            return null;

        var modules = new SortedSet<string>(StringComparer.Ordinal);
        var externAliases = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var reference in compilation.References)
        {
            token.ThrowIfCancellationRequested();
            if (compilation.GetAssemblyOrModuleSymbol(reference) is not IAssemblySymbol assembly) continue;
            var marker = "TUtility.Generated." + GetModuleName(assembly.Name);
            if (assembly.GetTypeByMetadataName(marker) is not { DeclaredAccessibility: Accessibility.Public, IsStatic: true }) continue;

            // 仅通过别名引用的程序集无法用 global:: 访问，任取一个已声明的别名即可定位标记。
            var aliases = reference.Properties.Aliases;
            var qualifier = "global";
            if (!aliases.IsDefaultOrEmpty && !aliases.Contains("global"))
            {
                qualifier = "@" + aliases[0];
                externAliases.Add(qualifier);
            }
            modules.Add(qualifier + "::" + marker);
        }
        if (modules.Count == 0) return null;

        var directives = new StringBuilder();
        foreach (var alias in externAliases)
            directives.Append("extern alias ").Append(alias).AppendLine(";");
        var calls = new StringBuilder();
        foreach (var marker in modules)
        {
            calls.Append("        global::System.Runtime.CompilerServices.RuntimeHelpers.RunModuleConstructor(typeof(")
                .Append(marker).AppendLine(").Module.ModuleHandle);");
        }
        return $$"""
            {{directives}}namespace TUtility.Generated;

            /// <summary>在宿主构建服务容器之前激活随本次编译引用的内置模块。</summary>
            internal static class AppStartupReferences
            {
                /// <summary>每个程序集由 CLR 执行自己的模块初始化器，已加载模块不会重复登记。</summary>
                [global::System.Runtime.CompilerServices.ModuleInitializer]
                internal static void Initialize()
                {
            {{calls}}    }
            }
            """;
    }

    /// <summary>只检查当前声明的继承链。由编译器解析无实参调用，保留重载选择和默认值语义。</summary>
    private static (string Name, int? Order, Location? Invalid)? GetStartup(GeneratorSyntaxContext context, CancellationToken token)
    {
        var declaration = (ClassDeclarationSyntax)context.Node;
        var model = context.SemanticModel;
        var type = model.GetDeclaredSymbol(declaration, token);
        if (type == null || type.IsAbstract || type.IsGenericType) return null;

        var compilation = model.Compilation;
        var startup = compilation.GetTypeByMetadataName("TUtility.AppStartup");
        if (startup == null) return null;
        var parent = type.BaseType;
        while (parent != null && !SymbolEqualityComparer.Default.Equals(parent, startup))
            parent = parent.BaseType;
        if (parent == null) return null;

        var name = type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        var creation = SyntaxFactory.ObjectCreationExpression(SyntaxFactory.ParseTypeName(name))
            .WithArgumentList(SyntaxFactory.ArgumentList());
        var constructor = model.GetSpeculativeSymbolInfo(declaration.SpanStart, creation, SpeculativeBindingOption.BindAsExpression).Symbol;
        if (type.IsFileLocal || constructor == null || !compilation.IsSymbolAccessibleWithin(constructor, compilation.Assembly))
            return (name, null, declaration.Identifier.GetLocation());

        var attribute = compilation.GetTypeByMetadataName("TUtility.AppStartupOrderAttribute");
        foreach (var item in type.GetAttributes())
        {
            if (attribute != null && SymbolEqualityComparer.Default.Equals(item.AttributeClass, attribute)
                && item.ConstructorArguments.Length == 1 && item.ConstructorArguments[0].Value is int order)
                return (name, order, null);
        }
        return (name, null, null);
    }

    /// <summary>合并分部声明，特性未指定顺序时由运行器读取同一实例的 Order。</summary>
    private static void GenerateModule(SourceProductionContext output, ImmutableArray<(string Name, int? Order, Location? Invalid)> items, string assemblyName)
    {
        if (items.IsDefaultOrEmpty) return;
        var registrations = new StringBuilder();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items.OrderBy(static item => item.Name, StringComparer.Ordinal))
        {
            if (!names.Add(item.Name)) continue;
            if (item.Invalid != null)
            {
                output.ReportDiagnostic(Diagnostic.Create(_invalidConstructor, item.Invalid, item.Name));
                continue;
            }
            registrations.Append("        global::TUtility.AppStartupRunner.Register(static () => new ").Append(item.Name).Append("()");
            if (item.Order is int order)
                registrations.Append(", ").Append(order.ToString(CultureInfo.InvariantCulture));
            registrations.AppendLine(");");
        }

        if (registrations.Length == 0) return;
        output.AddSource("AppStartupModule.g.cs", $$"""
            namespace TUtility.Generated;

            /// <summary>供引用方激活本模块，启动类和创建方法由模块内部管理。</summary>
            [global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]
            public static class {{GetModuleName(assemblyName)}}
            {
                /// <summary>将工厂交给共享运行器，同一类型只登记一次。</summary>
                [global::System.Runtime.CompilerServices.ModuleInitializer]
                internal static void Register()
                {
            {{registrations}}    }
            }
            """);
    }
}
