using System;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Dydo.Analyzers;

internal static class CommentRule
{
    internal static Violation? Evaluate(CommentBlock block, Func<MemberDeclarationSyntax, bool> isPublished)
    {
        var content = string.Join("\n", block.Lines);
        if (ToolDirective.Is(block) || CommentForms.IsTodoOrQuirk(block.Lines))
        {
            return ContentBans.Find(content);
        }

        if (!block.IsDoc)
        {
            return Violation.NotAForm;
        }

        if (block.LedMember is not { } member || !isPublished(member))
        {
            return Violation.OffSurface;
        }

        return ContentBans.Find(content) ?? DocShape.Check(content);
    }
}
