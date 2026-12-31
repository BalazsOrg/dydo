namespace DynaDocs.Tests.Docs;

using Dytest.TestTags;

public sealed partial class CheckDocumentTests
{
    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("_future-features.md (a legacy record's area, type, status, Rationale, Related link, linear-reference and delivery fields)")]
    [Trait("Job", "contract: _future-features.md (a legacy record's area, type, status, Rationale, Related link, linear-reference and delivery fields)")]
    [InlineData(Idea + Sections, 0, null)]
    [InlineData(Promoted + "linear-reference: https://linear.app/acme/issue/DYD-34/close-validators\n---\n\n# Idea\n" + Sections, 0, null)]
    [InlineData(Promoted + "linear-reference: https://linear.app/acme/issue/DYD-34\n---\n\n# Idea\n" + Sections, 0, null)]
    [InlineData(Promoted + "linear-reference: https://linear.app/acme/project/dydo-30-0123456789ab\n---\n\n# Idea\n" + Sections, 0, null)]
    [InlineData(Promoted + "linear-reference: https://linear.app/acme/initiative/grow-0123456789ab\n---\n\n# Idea\n" + Sections, 0, null)]
    [InlineData(Promoted + "---\n\n# Idea\n" + Sections, 1, "linear-reference")]
    [InlineData(Promoted + "linear-reference: https://linear.app/acme/project/dydo-30-0123456789AB\n---\n\n# Idea\n" + Sections, 1, "linear-reference")]
    [InlineData(Promoted + "linear-reference: https://example.com/acme/issue/DYD-34\n---\n\n# Idea\n" + Sections, 1, "linear-reference")]
    [InlineData(Promoted + "linear-reference: https://linear.app/acme/issue/DYD-34\nlinear-reference: https://linear.app/acme/issue/DYD-35\n---\n\n# Idea\n" + Sections, 1, "linear-reference")]
    [InlineData(Promoted + "linear-reference: https://linear.app/acme/issue/DYD-34 # c\n---\n\n# Idea\n" + Sections, 0, null)]
    [InlineData(Promoted + "linear-reference: \"https://linear.app/acme/issue/DYD-34\"\n---\n\n# Idea\n" + Sections, 0, null)]
    [InlineData(Promoted + "linear-reference: https://linear.app/acme/issue/DYD-34#comment\n---\n\n# Idea\n" + Sections, 1, "linear-reference")]
    [InlineData(Promoted + "linear-reference: # none yet\n---\n\n# Idea\n" + Sections, 1, "linear-reference")]
    [InlineData("---\narea: project\ntype: concept\nstatus: idea\nlinear-reference: # none yet\n---\n\n# Idea\n" + Sections, 0, null)]
    [InlineData("---\narea: project\ntype: concept\nstatus: idea\nlinear-reference: https://linear.app/acme/issue/DYD-34\n---\n\n# Idea\n" + Sections, 1, "linear-reference")]
    [InlineData("---\narea: project\ntype: concept\nstatus: idea\nlinear-reference:\n  - https://linear.app/acme/issue/DYD-34\n---\n\n# Idea\n" + Sections, 1, "linear-reference")]
    [InlineData("---\narea: project\ntype: concept\nstatus: idea\nlinear-reference:\n- https://linear.app/acme/issue/DYD-34\n---\n\n# Idea\n" + Sections, 1, "linear-reference")]
    [InlineData("---\narea: project\ntype: concept\nstatus: idea\nlinear-reference:\n  https://linear.app/acme/issue/DYD-34\n---\n\n# Idea\n" + Sections, 1, "linear-reference")]
    [InlineData("---\narea: project\ntype: concept\nstatus: idea\nlinear-reference: # later\n\n  # c\n  https://linear.app/acme/issue/DYD-34\n---\n\n# Idea\n" + Sections, 1, "linear-reference")]
    [InlineData("---\narea: project\ntype: concept\nstatus: idea\nlinear-reference: \"\"\n---\n\n# Idea\n" + Sections, 1, "linear-reference")]
    [InlineData("---\narea: project\ntype: concept\nstatus: idea\nlinear-reference:\n  # later\nowner: someone\n---\n\n# Idea\n" + Sections, 0, null)]
    [InlineData(Promoted + "linear-reference: https://linear.app/acme/issue/DYD-34\nlinear-reference:\n  - https://linear.app/acme/issue/DYD-34\n---\n\n# Idea\n" + Sections, 1, "linear-reference")]
    [InlineData("---\narea: project\ntype: concept\nstatus: backlog\n---\n\n# Idea\n" + Sections, 1, "status")]
    [InlineData("---\narea: project\ntype: guide\nstatus: idea\n---\n\n# Idea\n" + Sections, 1, "concept")]
    [InlineData("---\narea: project\ntype: concept\nstatus: idea\npriority: high\n---\n\n# Idea\n" + Sections, 1, "priority")]
    [InlineData("---\narea: project\ntype: concept\nstatus: idea\nassignee: someone\n---\n\n# Idea\n" + Sections, 1, "assignee")]
    [InlineData("---\narea: project\ntype: concept\nstatus: idea\nsub-ticket: DYD-9\n---\n\n# Idea\n" + Sections, 1, "sub-ticket")]
    [InlineData(Idea + "\n## Related\n\n[Decision](../decisions/001-one.md)\n", 1, "Rationale")]
    [InlineData(Idea + "\n## Rationale\n\n## Related\n\n[Decision](../decisions/001-one.md)\n", 1, "Rationale")]
    [InlineData(Idea + "\n## Rationale\n\nWorth it.\n", 1, "Related")]
    [InlineData(Idea + "\n## Rationale\n\nWorth it.\n\n## Related\n\nNo link.\n", 1, "Related")]
    [InlineData(Idea + "\n## Rationale\n\nWorth it.\n\n## Related\n\n[Web](https://example.com/knowledge)\n", 1, "Related")]
    [InlineData(Idea + "\n```md\n## Rationale\n\nExample.\n\n## Related\n\n[Decision](../decisions/001-one.md)\n```\n", 1, "Rationale")]
    public void FutureFeatureRecord_HasItsLegacyShape(string text, int exit, string? word)
    {
        using var docs = new DocsCase();
        docs.Write("project/decisions/001-one.md", Decision + "status: accepted\ndate: 2025-01-15\n---\n\n# One\n\nA decision.\n");

        Checked(docs, "project/future-features/idea.md", text, exit, word);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("_future-features.md (the legacy shape binds records in the folder itself, nowhere else)")]
    [Trait("Job", "contract: _future-features.md (the legacy shape binds records in the folder itself, nowhere else)")]
    [InlineData("project/future-features/nested/idea.md")]
    [InlineData("project/ideas/idea.md")]
    public void ADocumentOutsideTheFutureFeaturesFolder_IsNoRecord(string path) =>
        Checked(path, Idea + "\nNo sections.\n", 0, null);
}
