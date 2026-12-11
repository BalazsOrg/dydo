using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Dydo.Analyzers;

internal static class CommentText
{
    private static readonly Regex LineBreak = new(@"\r\n|[\r\n\u0085  ]", RegexOptions.CultureInvariant);

    internal static bool IsComment(SyntaxTrivia trivia) => trivia.Kind() is SyntaxKind.SingleLineCommentTrivia
        or SyntaxKind.MultiLineCommentTrivia
        or SyntaxKind.SingleLineDocumentationCommentTrivia
        or SyntaxKind.MultiLineDocumentationCommentTrivia;

    internal static bool IsDocLine(SyntaxTrivia trivia) =>
        trivia.IsKind(SyntaxKind.SingleLineCommentTrivia) && IsTripleSlash(trivia.ToString());

    internal static bool IsDoc(SyntaxTrivia trivia) => trivia.Kind() switch
    {
        SyntaxKind.SingleLineDocumentationCommentTrivia or SyntaxKind.MultiLineDocumentationCommentTrivia => true,
        SyntaxKind.SingleLineCommentTrivia => IsTripleSlash(trivia.ToString()),
        SyntaxKind.MultiLineCommentTrivia => IsSlashStarStar(trivia.ToString()),
        _ => false,
    };

    internal static IEnumerable<string> Lines(SyntaxTrivia trivia)
    {
        var text = trivia.ToFullString();
        return trivia.Kind() switch
        {
            SyntaxKind.SingleLineCommentTrivia => new[] { text.Substring(IsTripleSlash(text) ? 3 : 2).Trim() },
            SyntaxKind.SingleLineDocumentationCommentTrivia => LineBreak.Split(text).Select(WithoutTripleSlash),
            _ => BlockLines(text),
        };
    }

    private static bool IsTripleSlash(string text) =>
        text.StartsWith("///", StringComparison.Ordinal) && (text.Length == 3 || text[3] != '/');

    private static bool IsSlashStarStar(string text) =>
        text.StartsWith("/**", StringComparison.Ordinal) && text.Length > 3 && text[3] is not '/' and not '*';

    private static string WithoutTripleSlash(string line)
    {
        var trimmed = line.TrimStart();
        return (trimmed.StartsWith("///", StringComparison.Ordinal) ? trimmed.Substring(3) : trimmed).Trim();
    }

    private static IEnumerable<string> BlockLines(string text)
    {
        var start = text.StartsWith("/**", StringComparison.Ordinal) && text.Length > 3 && text[3] != '/' ? 3 : 2;
        var end = text.EndsWith("*/", StringComparison.Ordinal) ? Math.Max(start, text.Length - 2) : text.Length;
        return LineBreak.Split(text.Substring(start, end - start)).Select(WithoutDecoration);
    }

    private static string WithoutDecoration(string line)
    {
        var trimmed = line.Trim();
        return (trimmed.StartsWith("*", StringComparison.Ordinal) ? trimmed.Substring(1) : trimmed).Trim();
    }
}
