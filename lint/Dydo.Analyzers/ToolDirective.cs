using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Dydo.Analyzers;

internal static class ToolDirective
{
    private const string ReSharperWord = "ReSharper";

    private static readonly Regex ReSharper = new(@"^//\s*ReSharper\s+(?:disable|restore)(?:\s|$)", RegexOptions.CultureInvariant);

    private static readonly Regex Separator = new(@"\s-{2,}\s", RegexOptions.CultureInvariant);

    internal static bool Is(CommentBlock block) =>
        PragmaOf(block.Token) is not null
        || (block.IsPlainLineComment && block.FirstText.IndexOf(ReSharperWord, StringComparison.Ordinal) >= 0 && ReSharper.IsMatch(block.FirstText));

    internal static bool IsReasoned(CommentBlock block)
    {
        if (block.Lines.Count != 1 || !block.FirstText.StartsWith("//", StringComparison.Ordinal))
        {
            return false;
        }

        var text = block.Lines[0];
        if (PragmaOf(block.Token) is null)
        {
            var separator = Separator.Match(text);
            text = separator.Success ? text.Substring(separator.Index + separator.Length) : string.Empty;
        }

        return Enumerable.Range(0, text.Length).Any(index => char.IsLetter(text, index));
    }

    internal static IEnumerable<DirectiveTriviaSyntax> PragmasWithoutComment(SyntaxNode root)
    {
        if (root is not CSharpSyntaxNode node || !node.ContainsDirectives)
        {
            yield break;
        }

        for (var directive = node.GetFirstDirective(IsUncommentedPragma); directive is not null; directive = directive.GetNextDirective(IsUncommentedPragma))
        {
            yield return directive;
        }
    }

    private static bool IsUncommentedPragma(DirectiveTriviaSyntax directive) =>
        directive is PragmaWarningDirectiveTriviaSyntax pragma && IsDisableOrRestore(pragma) && !pragma.DescendantTrivia().Any(CommentText.IsComment);

    private static PragmaWarningDirectiveTriviaSyntax? PragmaOf(SyntaxToken token) =>
        (token.Parent as PragmaWarningDirectiveTriviaSyntax ?? token.Parent?.Parent as PragmaWarningDirectiveTriviaSyntax) is { } pragma
        && IsDisableOrRestore(pragma)
            ? pragma
            : null;

    private static bool IsDisableOrRestore(PragmaWarningDirectiveTriviaSyntax pragma) =>
        pragma.DisableOrRestoreKeyword.Kind() is SyntaxKind.DisableKeyword or SyntaxKind.RestoreKeyword;
}
