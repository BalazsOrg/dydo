using System;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Dydo.Analyzers;

// TODO(remove-when: DYD-2458 rules the tool directive's reason, and this seam checks it)
internal static class ToolDirective
{
    private const string ReSharperWord = "ReSharper";

    private static readonly Regex ReSharper = new(@"^//\s*ReSharper\s+(?:disable|restore)(?:\s|$)", RegexOptions.CultureInvariant);

    internal static bool Is(CommentBlock block) =>
        IsPragmaWarningComment(block.Token)
        || (block.IsPlainLineComment && block.FirstText.IndexOf(ReSharperWord, StringComparison.Ordinal) >= 0 && ReSharper.IsMatch(block.FirstText));

    private static bool IsPragmaWarningComment(SyntaxToken token) =>
        (token.Parent as PragmaWarningDirectiveTriviaSyntax ?? token.Parent?.Parent as PragmaWarningDirectiveTriviaSyntax) is { } pragma
        && pragma.DisableOrRestoreKeyword.Kind() is SyntaxKind.DisableKeyword or SyntaxKind.RestoreKeyword;
}
