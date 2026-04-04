//------------------------------------------------------------------------------
//  此代码版权声明为全文件覆盖，如有原作者特别声明，会在下方手动补充
//  此代码版权（除特别声明外的代码）归作者本人Diego所有
//  源代码使用协议遵循本仓库的开源协议及附加协议
//  Gitee源代码仓库：https://gitee.com/diego2098/ThingsGateway
//  Github源代码仓库：https://github.com/kimdiego2098/ThingsGateway
//  使用文档：https://thingsgateway.cn/
//  QQ群：605534569
//------------------------------------------------------------------------------

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace TUtility.Analyzers;

/// <summary>
/// 字符串插值缺失分析器
/// 检测字符串字面量中包含占位符模式但未使用字符串插值的情况
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MissingStringInterpolationAnalyzer : DiagnosticAnalyzer
{
    /// <summary>
    /// 诊断ID
    /// </summary>
    public const string DiagnosticId = "CT0003";

    /// <summary>
    /// 诊断规则描述
    /// </summary>
    private static readonly DiagnosticDescriptor Rule = new(
        DiagnosticId,
        title: "String contains placeholders but is not interpolated",
        messageFormat: "String contains placeholder pattern {0} but is neither an interpolated string nor a string.Format format string",
        category: "Usage",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>
    /// 占位符正则表达式，用于匹配 {name} 或 {0} 等格式的占位符
    /// </summary>
    private static readonly Regex PlaceholderRegex = new(
        @"(?<!\{)\{(?:[A-Za-z_][A-Za-z0-9_]*|\d+)(?:,[^{}]+)?(?:\:[^{}]+)?\}(?!\})",
        RegexOptions.Compiled);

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
        context.RegisterSyntaxNodeAction(AnalyzeStringLiteral, SyntaxKind.StringLiteralExpression);
    }

    /// <summary>
    /// 分析字符串字面量节点
    /// </summary>
    /// <param name="context">语法节点分析上下文</param>
    private static void AnalyzeStringLiteral(SyntaxNodeAnalysisContext context)
    {
        var literal = (LiteralExpressionSyntax)context.Node;
        var text = literal.Token.ValueText;

        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        var match = PlaceholderRegex.Match(text);
        if (!match.Success)
        {
            return;
        }

        if (ShouldSkip(literal, context))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Rule, literal.GetLocation(), match.Value));
    }

    /// <summary>
    /// 判断是否应跳过该字符串字面量的分析
    /// </summary>
    /// <param name="literal">字符串字面量表达式</param>
    /// <param name="context">语法节点分析上下文</param>
    /// <returns>如果应跳过则返回true，否则返回false</returns>
    private static bool ShouldSkip(LiteralExpressionSyntax literal, SyntaxNodeAnalysisContext context)
    {
        if (literal.FirstAncestorOrSelf<AttributeSyntax>() is not null)
        {
            return true;
        }

        if (literal.Parent is EqualsValueClauseSyntax)
        {
            return true;
        }

        return IsFormatArgument(literal, context);
    }

    /// <summary>
    /// 判断字符串字面量是否作为格式化参数使用
    /// </summary>
    /// <param name="literal">字符串字面量表达式</param>
    /// <param name="context">语法节点分析上下文</param>
    /// <returns>如果是格式化参数则返回true，否则返回false</returns>
    private static bool IsFormatArgument(LiteralExpressionSyntax literal, SyntaxNodeAnalysisContext context)
    {
        if (literal.Parent is not ArgumentSyntax argument || argument.Parent is not BaseArgumentListSyntax argumentList)
        {
            return false;
        }

        if (argumentList.Parent is not InvocationExpressionSyntax invocation)
        {
            return false;
        }

        var argumentIndex = argumentList.Arguments.IndexOf(argument);
        if (argumentIndex < 0)
        {
            return false;
        }

        if (TryGetStringFormatMethod(invocation, context, out var targetMethod))
        {
            return HasFormatParameter(targetMethod, argumentIndex);
        }

        return IsStringFormatInvocation(invocation, context)
            && IsFormatArgumentByPosition(argumentList, argumentIndex, context);
    }

    /// <summary>
    /// 尝试获取字符串格式化方法
    /// </summary>
    /// <param name="invocation">调用表达式</param>
    /// <param name="context">语法节点分析上下文</param>
    /// <param name="targetMethod">目标方法符号</param>
    /// <returns>如果找到则返回true，否则返回false</returns>
    private static bool TryGetStringFormatMethod(InvocationExpressionSyntax invocation, SyntaxNodeAnalysisContext context, out IMethodSymbol? targetMethod)
    {
        targetMethod = null;
        var symbol = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol;
        if (symbol is IMethodSymbol method)
        {
            targetMethod = method;
            return true;
        }
        return false;
    }

    /// <summary>
    /// 检查方法是否具有格式化参数
    /// </summary>
    /// <param name="method">方法符号</param>
    /// <param name="argumentIndex">参数索引</param>
    /// <returns>如果具有格式化参数则返回true，否则返回false</returns>
    private static bool HasFormatParameter(IMethodSymbol? method, int argumentIndex)
    {
        if (method == null)
            return false;

        var parameters = method.Parameters;
        if (argumentIndex >= parameters.Length)
            return false;

        var param = parameters[argumentIndex];
        return param.Type?.SpecialType == SpecialType.System_String &&
               (param.Name.Contains("format", StringComparison.OrdinalIgnoreCase) ||
                parameters.Any(p => p.Name.Contains("format", StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>
    /// 判断是否为string.Format调用
    /// </summary>
    /// <param name="invocation">调用表达式</param>
    /// <param name="context">语法节点分析上下文</param>
    /// <returns>如果是string.Format调用则返回true，否则返回false</returns>
    private static bool IsStringFormatInvocation(InvocationExpressionSyntax invocation, SyntaxNodeAnalysisContext context)
    {
        var symbol = context.SemanticModel.GetSymbolInfo(invocation, context.CancellationToken).Symbol;
        if (symbol is not IMethodSymbol method)
            return false;

        return method.ContainingType?.SpecialType == SpecialType.System_String &&
               method.Name == "Format";
    }

    /// <summary>
    /// 根据位置判断是否为格式化参数
    /// </summary>
    /// <param name="argumentList">参数列表</param>
    /// <param name="argumentIndex">参数索引</param>
    /// <param name="context">语法节点分析上下文</param>
    /// <returns>如果是格式化参数则返回true，否则返回false</returns>
    private static bool IsFormatArgumentByPosition(BaseArgumentListSyntax argumentList, int argumentIndex, SyntaxNodeAnalysisContext context)
    {
        return argumentIndex == 0;
    }
}
