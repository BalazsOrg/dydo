using System.Collections.Generic;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Dydo.Analyzers;

internal static class CommentScan
{
    internal static IEnumerable<CommentBlock> Blocks(SyntaxNode root)
    {
        foreach (var token in root.DescendantTokens(descendIntoTrivia: true))
        {
            foreach (var block in InList(token, token.LeadingTrivia, leading: true))
            {
                yield return block;
            }

            foreach (var block in InList(token, token.TrailingTrivia, leading: false))
            {
                yield return block;
            }
        }
    }

    private static IEnumerable<CommentBlock> InList(SyntaxToken token, SyntaxTriviaList list, bool leading)
    {
        var index = 0;
        while (index < list.Count)
        {
            if (!CommentText.IsComment(list[index]))
            {
                index++;
                continue;
            }

            var last = index;
            while (CommentText.IsDocLine(list[index]) && NextDocLine(list, last + 1) is { } next)
            {
                last = next;
            }

            yield return CommentBlock.Create(token, list, index, last, leading);
            index = last + 1;
        }
    }

    private static int? NextDocLine(SyntaxTriviaList list, int start)
    {
        var index = SkipWhitespace(list, start);
        if (index >= list.Count || !list[index].IsKind(SyntaxKind.EndOfLineTrivia))
        {
            return null;
        }

        index = SkipWhitespace(list, index + 1);
        return index < list.Count && CommentText.IsDocLine(list[index]) ? index : null;
    }

    private static int SkipWhitespace(SyntaxTriviaList list, int index)
    {
        while (index < list.Count && list[index].IsKind(SyntaxKind.WhitespaceTrivia))
        {
            index++;
        }

        return index;
    }
}
