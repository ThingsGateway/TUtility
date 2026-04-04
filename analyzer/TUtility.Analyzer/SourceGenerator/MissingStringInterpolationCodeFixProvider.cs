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
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Collections.Immutable;
using System.Composition;

namespace TUtility.Analyzers;

/// <summary>
/// 字符串插值缺失代码修复提供器
/// 提供将字符串字面量转换为插值字符串的代码修复功能
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MissingStringInterpolationCodeFixProvider)), Shared]
public sealed class MissingStringInterpolationCodeFixProvider : CodeFixProvider
{
    /// <summary>
    /// 获取可修复的诊断ID集合
    /// </summary>
    public override ImmutableArray<string> FixableDiagnosticIds
        => ImmutableArray.Create(MissingStringInterpolationAnalyzer.DiagnosticId);

    /// <summary>
    /// 获取批量修复提供器
    /// </summary>
    /// <returns>批量修复提供器实例</returns>
    public override FixAllProvider GetFixAllProvider()
        => WellKnownFixAllProviders.BatchFixer;

    /// <summary>
    /// 注册代码修复
    /// </summary>
    /// <param name="context">代码修复上下文</param>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return;
        }

        var diagnostic = context.Diagnostics[0];
        var node = root.FindNode(diagnostic.Location.SourceSpan);
        if (node is not LiteralExpressionSyntax literal)
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                title: "Convert to interpolated string",
                createChangedDocument: cancellationToken => ConvertToInterpolatedStringAsync(context.Document, literal, cancellationToken),
                equivalenceKey: "ConvertToInterpolatedString"),
            diagnostic);
    }

    /// <summary>
    /// 将字符串字面量转换为插值字符串
    /// </summary>
    /// <param name="document">当前文档</param>
    /// <param name="literal">字符串字面量表达式</param>
    /// <param name="cancellationToken">取消令牌</param>
    /// <returns>修改后的文档</returns>
    private static async Task<Document> ConvertToInterpolatedStringAsync(Document document, LiteralExpressionSyntax literal, CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return document;
        }

        var tokenText = literal.Token.Text;
        if (string.IsNullOrEmpty(tokenText))
        {
            return document;
        }

        var interpolatedExpression = SyntaxFactory.ParseExpression("$" + tokenText)
            .WithTriviaFrom(literal);

        var newRoot = root.ReplaceNode(literal, interpolatedExpression);
        return document.WithSyntaxRoot(newRoot);
    }
}
