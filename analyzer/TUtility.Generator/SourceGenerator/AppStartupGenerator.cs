using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using System.Collections.Immutable;
using System.Text;

namespace TUtility.Analyzers;

/// <summary>
/// 应用启动类型收集器源生成器。
/// <para>
/// 该生成器会扫描当前编译项目及其引用的所有程序集，查找所有继承自 <c>AppStartup</c> 的非抽象类，
/// 并生成 <c>AppStartupRunner</c> 静态类，提供统一的初始化入口方法。
/// </para>
/// <para>
/// 支持两种方式指定执行顺序：
/// <list type="bullet">
///   <item><description>当前项目中的类：通过 <c>Order</c> 属性或 <c>AppStartupOrderAttribute</c> 特性指定</description></item>
///   <item><description>引用程序集中的类：必须通过 <c>AppStartupOrderAttribute</c> 特性指定</description></item>
/// </list>
/// </para>
/// </summary>
[Generator]
public sealed class AppStartupGenerator : IIncrementalGenerator
{
    /// <summary>
    /// AppStartup 基类的完全限定名。
    /// </summary>
    private const string AppStartupFullName = "TUtility.AppStartup";

    /// <summary>
    /// AppStartupOrderAttribute 特性的完全限定名。
    /// </summary>
    private const string AppStartupOrderAttributeFullName = "TUtility.AppStartupOrderAttribute";

    /// <summary>
    /// 初始化源生成器。
    /// </summary>
    /// <param name="context">增量生成器初始化上下文。</param>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var syntaxStartupTypes = context.SyntaxProvider
            .CreateSyntaxProvider(
                predicate: static (node, _) => node is ClassDeclarationSyntax cds && cds.BaseList != null,
                transform: static (ctx, ct) => GetStartupInfoFromSyntax(ctx, ct))
            .Where(static info => info is not null);

        var combined = context.CompilationProvider.Combine(syntaxStartupTypes.Collect());

        context.RegisterSourceOutput(combined, static (spc, pair) =>
        {
            var (compilation, syntaxTypes) = pair;
            var allTypes = GetAllStartupTypes(compilation, syntaxTypes!, spc.CancellationToken);

            if (allTypes.IsEmpty)
                return;

            GenerateSource(spc, allTypes);
        });
    }

    /// <summary>
    /// 从语法节点获取启动类型信息。
    /// <para>此方法用于分析当前编译项目中的类定义，可以精确解析 Order 属性值。</para>
    /// </summary>
    /// <param name="ctx">生成器语法上下文。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>启动类型信息，如果不是有效的启动类型则返回 null。</returns>
    private static StartupInfo? GetStartupInfoFromSyntax(GeneratorSyntaxContext ctx, System.Threading.CancellationToken ct)
    {
        var classDecl = (ClassDeclarationSyntax)ctx.Node;
        var symbol = ctx.SemanticModel.GetDeclaredSymbol(classDecl, ct);
        if (symbol is null || symbol.IsAbstract || symbol.IsStatic)
            return null;

        var appStartupType = ctx.SemanticModel.Compilation.GetTypeByMetadataName(AppStartupFullName);
        if (appStartupType is null || !InheritsFrom(symbol, appStartupType))
            return null;

        int order = GetOrderFromSyntax(classDecl, ctx.SemanticModel, ct);

        return new StartupInfo(
            symbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat),
            order);
    }

    /// <summary>
    /// 获取所有启动类型（包括当前项目和引用程序集中的类型）。
    /// </summary>
    /// <param name="compilation">编译对象。</param>
    /// <param name="syntaxTypes">从语法分析获取的类型列表。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>所有启动类型的信息集合。</returns>
    private static ImmutableArray<StartupInfo> GetAllStartupTypes(
        Compilation compilation,
        ImmutableArray<StartupInfo?> syntaxTypes,
        System.Threading.CancellationToken ct)
    {
        var appStartupType = compilation.GetTypeByMetadataName(AppStartupFullName);
        if (appStartupType is null)
            return ImmutableArray<StartupInfo>.Empty;

        var result = ImmutableArray.CreateBuilder<StartupInfo>();
        var processedTypes = new HashSet<string>(StringComparer.Ordinal);

        foreach (var info in syntaxTypes)
        {
            if (info is not null)
            {
                processedTypes.Add(info.FullyQualifiedName);
                result.Add(info);
            }
        }

        foreach (var reference in compilation.References)
        {
            ct.ThrowIfCancellationRequested();

            var assemblySymbol = compilation.GetAssemblyOrModuleSymbol(reference) as IAssemblySymbol;
            if (assemblySymbol is null)
                continue;

            CollectStartupTypesFromAssembly(assemblySymbol.GlobalNamespace, appStartupType, compilation, processedTypes, result, ct);
        }

        return result.ToImmutable();
    }

    /// <summary>
    /// 从程序集的命名空间中收集启动类型。
    /// </summary>
    /// <param name="namespaceSymbol">命名空间符号。</param>
    /// <param name="appStartupType">AppStartup 基类符号。</param>
    /// <param name="compilation">编译对象。</param>
    /// <param name="processedTypes">已处理的类型集合，用于去重。</param>
    /// <param name="result">结果集合。</param>
    /// <param name="ct">取消令牌。</param>
    private static void CollectStartupTypesFromAssembly(
        INamespaceSymbol namespaceSymbol,
        INamedTypeSymbol appStartupType,
        Compilation compilation,
        HashSet<string> processedTypes,
        ImmutableArray<StartupInfo>.Builder result,
        System.Threading.CancellationToken ct)
    {
        foreach (var member in namespaceSymbol.GetMembers())
        {
            ct.ThrowIfCancellationRequested();

            if (member is INamespaceSymbol childNamespace)
            {
                CollectStartupTypesFromAssembly(childNamespace, appStartupType, compilation, processedTypes, result, ct);
            }
            else if (member is INamedTypeSymbol typeSymbol)
            {
                var fullyQualifiedName = typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                if (!processedTypes.Contains(fullyQualifiedName) &&
                    typeSymbol.TypeKind == TypeKind.Class &&
                    !typeSymbol.IsAbstract &&
                    !typeSymbol.IsStatic &&
                    InheritsFrom(typeSymbol, appStartupType))
                {
                    var order = GetOrderFromSymbol(typeSymbol, compilation);
                    result.Add(new StartupInfo(fullyQualifiedName, order));
                    processedTypes.Add(fullyQualifiedName);
                }

                foreach (var nested in typeSymbol.GetTypeMembers())
                {
                    CollectNestedTypesFromAssembly(nested, appStartupType, compilation, processedTypes, result, ct);
                }
            }
        }
    }

    /// <summary>
    /// 递归收集嵌套类型中的启动类型。
    /// </summary>
    /// <param name="typeSymbol">类型符号。</param>
    /// <param name="appStartupType">AppStartup 基类符号。</param>
    /// <param name="compilation">编译对象。</param>
    /// <param name="processedTypes">已处理的类型集合。</param>
    /// <param name="result">结果集合。</param>
    /// <param name="ct">取消令牌。</param>
    private static void CollectNestedTypesFromAssembly(
        INamedTypeSymbol typeSymbol,
        INamedTypeSymbol appStartupType,
        Compilation compilation,
        HashSet<string> processedTypes,
        ImmutableArray<StartupInfo>.Builder result,
        System.Threading.CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var fullyQualifiedName = typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        if (!processedTypes.Contains(fullyQualifiedName) &&
            typeSymbol.TypeKind == TypeKind.Class &&
            !typeSymbol.IsAbstract &&
            !typeSymbol.IsStatic &&
            InheritsFrom(typeSymbol, appStartupType))
        {
            var order = GetOrderFromSymbol(typeSymbol, compilation);
            result.Add(new StartupInfo(fullyQualifiedName, order));
            processedTypes.Add(fullyQualifiedName);
        }

        foreach (var nested in typeSymbol.GetTypeMembers())
        {
            CollectNestedTypesFromAssembly(nested, appStartupType, compilation, processedTypes, result, ct);
        }
    }

    /// <summary>
    /// 检查类型是否继承自指定基类。
    /// </summary>
    /// <param name="symbol">要检查的类型符号。</param>
    /// <param name="baseType">基类符号。</param>
    /// <returns>如果继承自指定基类则返回 true，否则返回 false。</returns>
    private static bool InheritsFrom(INamedTypeSymbol symbol, INamedTypeSymbol baseType)
    {
        var current = symbol.BaseType;
        while (current != null)
        {
            if (SymbolEqualityComparer.Default.Equals(current, baseType))
                return true;
            current = current.BaseType;
        }
        return false;
    }

    /// <summary>
    /// 从语法树解析 Order 属性值。
    /// <para>
    /// 支持以下形式的 Order 属性定义：
    /// <list type="bullet">
    ///   <item><description>表达式体属性：<c>public override int Order => 100;</c></description></item>
    ///   <item><description>带初始化器的属性：<c>public override int Order { get; } = 100;</c></description></item>
    ///   <item><description>get 访问器返回字面量：<c>public override int Order { get { return 100; } }</c></description></item>
    /// </list>
    /// </para>
    /// </summary>
    /// <param name="classDecl">类声明语法节点。</param>
    /// <param name="semanticModel">语义模型。</param>
    /// <param name="ct">取消令牌。</param>
    /// <returns>Order 值，如果无法解析则返回 0。</returns>
    private static int GetOrderFromSyntax(ClassDeclarationSyntax classDecl, SemanticModel semanticModel, System.Threading.CancellationToken ct)
    {
        foreach (var member in classDecl.Members)
        {
            if (member is PropertyDeclarationSyntax prop &&
                prop.Identifier.ValueText == "Order")
            {
                if (prop.ExpressionBody is ArrowExpressionClauseSyntax arrow &&
                    arrow.Expression is LiteralExpressionSyntax literal &&
                    literal.IsKind(SyntaxKind.NumericLiteralExpression) &&
                    literal.Token.Value is int val)
                {
                    return val;
                }

                if (prop.Initializer?.Value is LiteralExpressionSyntax initLiteral &&
                    initLiteral.IsKind(SyntaxKind.NumericLiteralExpression) &&
                    initLiteral.Token.Value is int initVal)
                {
                    return initVal;
                }

                if (prop.AccessorList != null)
                {
                    foreach (var accessor in prop.AccessorList.Accessors)
                    {
                        if (accessor.Keyword.IsKind(SyntaxKind.GetKeyword) &&
                            accessor.Body?.Statements.Count == 1 &&
                            accessor.Body.Statements[0] is ReturnStatementSyntax returnStmt &&
                            returnStmt.Expression is LiteralExpressionSyntax returnLiteral &&
                            returnLiteral.IsKind(SyntaxKind.NumericLiteralExpression) &&
                            returnLiteral.Token.Value is int returnVal)
                        {
                            return returnVal;
                        }
                    }
                }

                var symbol = semanticModel.GetDeclaredSymbol(prop, ct);
                if (symbol is not null)
                {
                    var expression = prop.ExpressionBody?.Expression ?? prop.Initializer?.Value;
                    if (expression is not null)
                    {
                        var constantValue = semanticModel.GetConstantValue(expression);
                        if (constantValue.HasValue && constantValue.Value is int constVal)
                            return constVal;
                    }
                }
            }
        }

        return 0;
    }

    /// <summary>
    /// 从类型符号获取 Order 值。
    /// <para>
    /// 此方法用于分析引用程序集中的类型，通过读取 <c>AppStartupOrderAttribute</c> 特性获取 Order 值。
    /// 由于引用程序集没有源代码，无法解析属性的表达式体，因此必须使用特性标注。
    /// </para>
    /// </summary>
    /// <param name="typeSymbol">类型符号。</param>
    /// <param name="compilation">编译对象。</param>
    /// <returns>Order 值，如果没有标注特性则返回 0。</returns>
    private static int GetOrderFromSymbol(INamedTypeSymbol typeSymbol, Compilation compilation)
    {
        var orderAttribute = typeSymbol.GetAttributes()
            .FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == AppStartupOrderAttributeFullName);

        if (orderAttribute is not null && orderAttribute.ConstructorArguments.Length > 0)
        {
            if (orderAttribute.ConstructorArguments[0].Value is int attrOrder)
                return attrOrder;
        }

        return 0;
    }

    /// <summary>
    /// 生成 AppStartupRunner 源代码。
    /// <para>
    /// 生成的代码包含两个静态方法：
    /// <list type="bullet">
    ///   <item><description><c>ConfigureServices</c>：按 Order 顺序调用所有启动类型的 <c>ConfigureServices</c> 方法</description></item>
    ///   <item><description><c>Configure</c>：按 Order 顺序调用所有启动类型的 <c>Configure</c> 方法</description></item>
    /// </list>
    /// </para>
    /// </summary>
    /// <param name="spc">源代码生产上下文。</param>
    /// <param name="types">启动类型信息集合。</param>
    private static void GenerateSource(SourceProductionContext spc, ImmutableArray<StartupInfo> types)
    {
        var sorted = types
            .OrderByDescending(t => t.Order)
            .ThenBy(t => t.FullyQualifiedName)
            .ToList();

        if (sorted.Count == 0)
            return;

        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("namespace TUtility;");
        sb.AppendLine();
        sb.AppendLine("/// <summary>");
        sb.AppendLine("/// 应用启动运行器，由源生成器自动生成。");
        sb.AppendLine("/// <para>");
        sb.AppendLine("/// 提供统一的初始化入口，按 Order 值从大到小的顺序执行所有 <see cref=\"AppStartup\"/> 子类。");
        sb.AppendLine("/// </para>");
        sb.AppendLine("/// </summary>");
        sb.AppendLine("public static class AppStartupRunner");
        sb.AppendLine("{");

        sb.AppendLine("    /// <summary>");
        sb.AppendLine("    /// 初始化服务注册。");
        sb.AppendLine("    /// <para>");
        sb.AppendLine("    /// 按 Order 值从大到小的顺序调用所有 <see cref=\"AppStartup\"/> 子类的 <c>ConfigureServices</c> 方法。");
        sb.AppendLine("    /// </para>");
        sb.AppendLine("    /// </summary>");
        sb.AppendLine("    /// <param name=\"services\">服务集合，用于注册依赖注入服务。</param>");
        sb.AppendLine("    public static void ConfigureServices(Microsoft.Extensions.DependencyInjection.IServiceCollection services)");
        sb.AppendLine("    {");
        foreach (var info in sorted)
        {
            sb.AppendLine($"        new {info.FullyQualifiedName}().ConfigureServices(services);");
        }
        sb.AppendLine("    }");
        sb.AppendLine();

        sb.AppendLine("    /// <summary>");
        sb.AppendLine("    /// 初始化应用配置。");
        sb.AppendLine("    /// <para>");
        sb.AppendLine("    /// 按 Order 值从大到小的顺序调用所有 <see cref=\"AppStartup\"/> 子类的 <c>Configure</c> 方法。");
        sb.AppendLine("    /// </para>");
        sb.AppendLine("    /// </summary>");
        sb.AppendLine("    /// <param name=\"serviceProvider\">服务提供器，用于获取已注册的服务。</param>");
        sb.AppendLine("    public static void Configure(System.IServiceProvider serviceProvider)");
        sb.AppendLine("    {");
        foreach (var info in sorted)
        {
            sb.AppendLine($"        new {info.FullyQualifiedName}().Configure(serviceProvider);");
        }
        sb.AppendLine("    }");

        sb.AppendLine("}");

        spc.AddSource("AppStartupRunner.g.cs", sb.ToString());
    }

    /// <summary>
    /// 启动类型信息。
    /// </summary>
    private sealed class StartupInfo
    {
        /// <summary>
        /// 类型的完全限定名。
        /// </summary>
        public string FullyQualifiedName { get; }

        /// <summary>
        /// 执行顺序，值越大越先执行。
        /// </summary>
        public int Order { get; }

        /// <summary>
        /// 初始化启动类型信息。
        /// </summary>
        /// <param name="fullyQualifiedName">类型的完全限定名。</param>
        /// <param name="order">执行顺序。</param>
        public StartupInfo(string fullyQualifiedName, int order)
        {
            FullyQualifiedName = fullyQualifiedName;
            Order = order;
        }
    }
}
