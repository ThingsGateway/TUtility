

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
