using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Dydo.Analyzers;

internal static class CommentScan
{
    internal static IEnumerable<CommentBlock> Blocks(SyntaxTree tree, CancellationToken cancellationToken)
    {
        var text = tree.GetText(cancellationToken).ToString();
        SyntaxNode? root = null;
        var position = text.IndexOf('/');
        while (position >= 0 && position + 1 < text.Length)
        {
            var next = position + 1;
            if (text[next] is '/' or '*')
            {
                root ??= tree.GetRoot(cancellationToken);
                var trivia = TriviaAt(root, position);
                if (CommentText.IsComment(trivia) && trivia.FullSpan.Start == position)
                {
                    var block = BlockAt(trivia);
                    yield return block;
                    next = block.Span.End;
                }
                else
                {
                    next = SkipPast(root, trivia, position);
                }
            }

            position = text.IndexOf('/', next);
        }
    }

    private static SyntaxTrivia TriviaAt(SyntaxNode root, int position)
    {
        var trivia = root.FindTrivia(position);
        return trivia.HasStructure && !CommentText.IsComment(trivia)
            ? trivia.GetStructure()!.FindTrivia(position, findInsideTrivia: true)
            : trivia;
    }

    private static int SkipPast(SyntaxNode root, SyntaxTrivia trivia, int position)
    {
        var end = trivia.RawKind == 0 ? root.FindToken(position, findInsideTrivia: true).Span.End : trivia.Span.End;
        return end > position ? end : position + 1;
    }

    private static CommentBlock BlockAt(SyntaxTrivia trivia)
    {
        var token = trivia.Token;
        var leading = trivia.SpanStart < token.SpanStart;
        var list = leading ? token.LeadingTrivia : token.TrailingTrivia;
        var index = list.IndexOf(trivia);
        var last = index;
        while (CommentText.IsDocLine(list[index]) && NextDocLine(list, last + 1) is { } next)
        {
            last = next;
        }

        return CommentBlock.Create(token, list, index, last, leading);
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
