using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Dydo.Analyzers;

internal sealed class CommentBlock
{
    private CommentBlock(SyntaxToken token, SyntaxTrivia first, TextSpan span, IReadOnlyList<string> lines, MemberDeclarationSyntax? ledMember)
    {
        Token = token;
        Span = span;
        Lines = lines;
        IsDoc = CommentText.IsDoc(first);
        IsPlainLineComment = first.IsKind(SyntaxKind.SingleLineCommentTrivia) && !IsDoc;
        FirstText = first.ToString();
        LedMember = ledMember;
    }

    internal SyntaxToken Token { get; }

    internal TextSpan Span { get; }

    internal IReadOnlyList<string> Lines { get; }

    internal bool IsDoc { get; }

    internal bool IsPlainLineComment { get; }

    internal string FirstText { get; }

    internal MemberDeclarationSyntax? LedMember { get; }

    internal static CommentBlock Create(SyntaxToken token, SyntaxTriviaList list, int first, int last, bool leading)
    {
        var comments = Enumerable.Range(first, last - first + 1).Select(index => list[index]).Where(CommentText.IsComment).ToList();
        var lines = comments.SelectMany(CommentText.Lines).ToList();
        var span = TextSpan.FromBounds(list[first].Span.Start, list[last].Span.End);
        var leads = leading && CommentText.IsDoc(list[first]) && OnlyLayoutAfter(list, last);
        return new CommentBlock(token, list[first], span, lines, leads ? MemberLedBy(token) : null);
    }

    private static bool OnlyLayoutAfter(SyntaxTriviaList list, int last) =>
        list.Skip(last + 1).All(trivia => trivia.Kind() is SyntaxKind.WhitespaceTrivia or SyntaxKind.EndOfLineTrivia);

    private static MemberDeclarationSyntax? MemberLedBy(SyntaxToken token)
    {
        for (var node = token.Parent; node is not null && node.GetFirstToken() == token; node = node.Parent)
        {
            if (node is MemberDeclarationSyntax member)
            {
                return member is BaseNamespaceDeclarationSyntax or GlobalStatementSyntax or IncompleteMemberSyntax ? null : member;
            }
        }

        return null;
    }
}
