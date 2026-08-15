//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://runtime.thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

using System.Collections.Immutable;

namespace TUtility.Analyzers;

/// <summary>
/// 优先使用UtcNow分析器
/// 检测使用DateTime.Now的情况，建议使用DateTime.UtcNow以避免时区问题
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PreferUtcNowAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// 诊断ID
    /// </summary>
    public const string DiagnosticId = "CT0002";

    /// <summary>
    /// 诊断规则描述
    /// </summary>
    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "Use DateTime.UtcNow",
        messageFormat: "Use 'DateTime.UtcNow' instead of 'DateTime.Now'",
        category: "Reliability",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>
    /// 获取支持的诊断描述符集合
    /// </summary>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics
        => ImmutableArray.Create(Rule);

    /// <summary>
    /// 初始化分析器
    /// </summary>
    /// <param name="context">分析上下文</param>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeMemberAccess, SyntaxKind.SimpleMemberAccessExpression);
    }

    /// <summary>
    /// 分析成员访问表达式
    /// </summary>
    /// <param name="context">语法节点分析上下文</param>
    private static void AnalyzeMemberAccess(SyntaxNodeAnalysisContext context)
    {
        var memberAccess = (MemberAccessExpressionSyntax)context.Node;

        if (memberAccess.Name.Identifier.ValueText != "Now")
        {
            return;
        }

        var symbol = context.SemanticModel.GetSymbolInfo(memberAccess, context.CancellationToken).Symbol as IPropertySymbol;
        if (symbol is null)
        {
            return;
        }

        if (!symbol.IsStatic || symbol.Name != "Now")
        {
            return;
        }

        if (symbol.ContainingType?.ToDisplayString() != "System.DateTime")
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, memberAccess.Name.GetLocation()));
    }
}
