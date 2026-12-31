using System;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Dydo.Analyzers;

internal static class CommentRule
{
    internal static Violation? Evaluate(CommentBlock block, Func<MemberDeclarationSyntax, bool> isPublished)
    {
        if (ToolDirective.Is(block))
        {
            return ContentBans.Find(Content(block)) ?? (ToolDirective.IsReasoned(block) ? null : Violation.NoReason);
        }

        if (CommentForms.IsTodoOrQuirk(block.Lines, out var banned))
        {
            return banned;
        }

        if (!block.IsDoc)
        {
            return Violation.NotAForm;
        }

        if (block.LedMember is not { } member || !isPublished(member))
        {
            return Violation.OffSurface;
        }

        var content = Content(block);
        return ContentBans.Find(content) ?? DocShape.Check(content);
    }

    private static string Content(CommentBlock block) => string.Join("\n", block.Lines);
}
