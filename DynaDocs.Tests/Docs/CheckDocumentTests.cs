namespace DynaDocs.Tests.Docs;

public sealed class CheckDocumentTests
{
    private const string Guide = DocsCase.Guide;
    private const string Body = "\n# Doc\n\nText.\n";
    private const string Decision = "---\narea: project\ntype: decision\n";

    [Fact]
    [Trait("Job", "trap: DYD-4997 check dropped code and emphasized words from both local and cross-page anchors")]
    public void HeadingAnchors_KeepAllVisibleWords()
    {
        using var docs = new DocsCase();
        const string headings = "## `dydo wait`\n\n## **Configure**\n\n## [Read **more**](#doc)\n\n## API`v2`\n\n## Order - process\n";
        const string links = "[wait](#dydo-wait) [setup](#configure) [read](#read-more) [api](#apiv2) [order](#order---process)\n";
        var here = docs.Write("guides/doc.md", Guide + Body + headings + "\n" + links);
        var there = docs.Write("guides/other.md", Guide + Body + links.Replace("(#", "(./doc.md#"));
        docs.Expect(0, "check");

        File.AppendAllText(here, "[short](#api)\n");
        File.AppendAllText(there, "[short](./doc.md#api)\n");
        var (_, output) = docs.Expect(1, "check");
        Assert.Contains("Broken link: #api", output);
        Assert.Contains("Broken link: ./doc.md#api", output);
    }

    [Fact]
    [Trait("Job", "trap: DYD-4410 check ignored full, collapsed, shortcut and image references")]
    public void Check_FollowsEachUsedReferenceAtItsOwnLine()
    {
        using var docs = new DocsCase();
        docs.Write("guides/source.md", Guide + Body + "[text][one]\n[two][]\n[three]\n![pic][four]\n\n"
            + "[one]: ./one.md\n[two]: ./two.md\n[three]: ./three.md\n[four]: ./four.png\n[unused]: ./unused.md\n");

        var (_, output) = docs.Expect(1, "check");

        Assert.Contains("Line 9: Broken link: ./one.md", output);
        Assert.Contains("Line 10: Broken link: ./two.md", output);
        Assert.Contains("Line 11: Broken link: ./three.md", output);
        Assert.Contains("Line 12: Broken link: ./four.png", output);
        Assert.DoesNotContain("unused.md", output);
    }

    [Fact]
    [Trait("Job", "trap: DYD-4410 graph omitted incoming links written as references")]
    public void Graph_CountsTheReferenceAtThePointOfUse()
    {
        using var docs = new DocsCase();
        var target = docs.Write("guides/target.md", Guide + Body);
        docs.Write("guides/source.md", Guide + Body + "[read][t]\n\n[t]: ./target.md#doc \"title\"\n");

        docs.Expect(0, "check");
        Assert.Contains("guides/source.md:9", docs.Expect(0, "graph", target, "--incoming").Output);
    }

    [Theory]
    [Trait("Job", "contract: writing-docs.md Frontmatter (required area and type, their values; status and date on a decision, date on a changelog, YYYY-MM-DD)")]
    [InlineData("guides/doc.md", Guide + Body, 0, null)]
    [InlineData("guides/doc.md", "# Doc\n\nText.\n", 1, "frontmatter")]
    [InlineData("guides/doc.md", "---\ntype: guide\n---\n" + Body, 1, "area")]
    [InlineData("guides/doc.md", "---\narea: guides\n---\n" + Body, 1, "type")]
    [InlineData("guides/doc.md", "---\narea: elsewhere\ntype: guide\n---\n" + Body, 1, "elsewhere")]
    [InlineData("guides/doc.md", "---\narea: guides\ntype: essay\n---\n" + Body, 1, "essay")]
    [InlineData("understand/doc.md", "---\narea: understand\ntype: concept\n---\n" + Body, 0, null)]
    [InlineData("reference/doc.md", "---\narea: reference\ntype: reference\n---\n" + Body, 0, null)]
    [InlineData("guides/doc.md", "---\narea: general\ntype: context\n---\n" + Body, 0, null)]
    [InlineData("guides/doc.md", "---\narea: frontend\ntype: pitfall\n---\n" + Body, 0, null)]
    [InlineData("guides/doc.md", "---\narea: backend\ntype: guide\n---\n" + Body, 0, null)]
    [InlineData("guides/doc.md", "---\narea: microservices\ntype: guide\n---\n" + Body, 0, null)]
    [InlineData("guides/doc.md", "---\narea: platform\ntype: guide\n---\n" + Body, 0, null)]
    [InlineData("guides/_guides.md", "---\narea: guides\ntype: folder-meta\n---\n" + Body, 0, null)]
    [InlineData("project/decisions/001-one.md", Decision + "status: accepted\ndate: 2025-01-15\n---\n" + Body, 0, null)]
    [InlineData("project/decisions/001-one.md", Decision + "status: proposed\ndate: 2025-01-15\n---\n" + Body, 0, null)]
    [InlineData("project/decisions/001-one.md", Decision + "status: deprecated\ndate: 2025-01-15\n---\n" + Body, 0, null)]
    [InlineData("project/decisions/001-one.md", Decision + "status: superseded\ndate: 2025-01-15\n---\n" + Body, 0, null)]
    [InlineData("project/decisions/001-one.md", Decision + "date: 2025-01-15\n---\n" + Body, 1, "status")]
    [InlineData("project/decisions/001-one.md", Decision + "status: pondering\ndate: 2025-01-15\n---\n" + Body, 1, "pondering")]
    [InlineData("project/decisions/001-one.md", Decision + "status: accepted\n---\n" + Body, 1, "date")]
    [InlineData("project/decisions/001-one.md", Decision + "status: accepted\ndate: 15/01/2025\n---\n" + Body, 1, "15/01/2025")]
    [InlineData("project/decisions/001-one.md", Decision + "status: accepted\ndate: 2025-02-30\n---\n" + Body, 1, "2025-02-30")]
    [InlineData("project/decisions/001-one.md", Decision + "status: accepted\ndate: \"2025-01-15\"\n---\n" + Body, 0, null)]
    [InlineData("project/decisions/001-one.md", Decision + "status: accepted\ndate: 2025-01-15 # approved\n---\n" + Body, 0, null)]
    [InlineData("project/decisions/001-one.md", Decision + "status: accepted\ndate: \"2025-01-15\" # c\n---\n" + Body, 0, null)]
    [InlineData("project/decisions/001-one.md", Decision + "status: accepted\ndate: \"2025-01-15 # c\"\n---\n" + Body, 1, "2025-01-15 # c")]
    [InlineData("project/decisions/001-one.md", Decision + "status: accepted\ndate: \"2025-01-15'\n---\n" + Body, 1, "Invalid date value")]
    [InlineData("project/decisions/001-one.md", "---\narea: project # a\ntype: decision # t\nstatus: accepted # s\ndate: 2025-01-15\n---\n" + Body, 0, null)]
    [InlineData("project/decisions/001-one.md", "---\narea: \"project\"\ntype: 'decision' # t\nstatus: \"accepted\"\ndate: 2025-01-15\n---\n" + Body, 0, null)]
    [InlineData("project/decisions/001-one.md", "---\narea: project\ntype: \"decision\"\nstatus: 'pondering'\ndate: 2025-01-15\n---\n" + Body, 1, "pondering")]
    [InlineData("guides/doc.md", "---\narea: guides#a\ntype: guide\n---\n" + Body, 1, "guides#a")]
    [InlineData("project/changelog/one.md", "---\narea: project\ntype: changelog\ndate: 2025-01-15\n---\n" + Body, 0, null)]
    [InlineData("project/changelog/one.md", "---\narea: project\ntype: changelog\ndate: 2025-1-5\n---\n" + Body, 1, "2025-1-5")]
    [InlineData("project/changelog/one.md", "---\narea: project\ntype: changelog\n---\n" + Body, 1, "date")]
    [InlineData("guides/doc.md", "---\r\narea: guides\r\ntype: guide\r\n---\r\n\r\n# Doc\r\n\r\nText.\r\n", 0, null)]
    public void Frontmatter_NamesTheFieldItNeeds(string path, string text, int exit, string? word) =>
        Checked(path, text, exit, word);

    [Theory]
    [Trait("Job", "contract: writing-docs.md Naming Conventions (kebab-case files and folders)")]
    [InlineData("guides/api-authentication.md", 0)]
    [InlineData("guides/API Authentication.md", 1)]
    [InlineData("guides/apiAuthentication.md", 1)]
    [InlineData("guides/api_authentication.md", 1)]
    [InlineData("guides/api-v2/doc.md", 0)]
    [InlineData("Guides/doc.md", 1)]
    [InlineData("guides/My Folder/doc.md", 1)]
    public void Naming_IsKebabCase(string path, int exit) =>
        Checked(path, Guide + Body, exit, exit == 0 ? null : "kebab-case");

    [Theory]
    [Trait("Job", "trap: DYD-5001 check discarded a folder's last dotted part or exempted it as a filename")]
    [InlineData("1. Getting Started", "1. Getting Started")]
    [InlineData("api.V2_Draft", "api.V2_Draft -> api.v2-draft")]
    [InlineData("CLAUDE.md", "CLAUDE.md -> claude.md")]
    public void CheckFile_ReportsTheWholeFolderName(string folder, string finding)
    {
        using var docs = new DocsCase();
        var file = docs.Write($"guides/{folder}/doc.md", Guide + Body);

        var (_, output) = docs.Expect(1, "check", file);

        Assert.Contains($"Folder name should be kebab-case: {finding}{Environment.NewLine}", output);
    }

    [Theory]
    [Trait("Job", "trap: DYD-5001 check suggested an invalid, unchanged or empty folder name")]
    [InlineData("Q&A")]
    [InlineData("q&a")]
    [InlineData("---")]
    public void Check_OmitsUnusableFolderSuggestions(string folder)
    {
        using var docs = new DocsCase();
        docs.Write($"guides/{folder}/doc.md", Guide + Body);

        var (_, output) = docs.Expect(1, "check");

        Assert.Contains($"Folder name should be kebab-case: {folder}{Environment.NewLine}", output);
    }

    [Fact]
    [Trait("Job", "trap: DYD-5001 rejecting all dotted folders or dropping the CLAUDE.md file exemption would reject a valid guide")]
    public void Check_AllowsAVersionedFolderAndAnExemptFile() =>
        Checked("guides/_v1.2.3/CLAUDE.md", Guide + Body, 0, null);

    [Theory]
    [Trait("Job", "contract: writing-docs.md Title and Optional Summary (an H1 is required; a summary, section or list may follow it)")]
    [InlineData("\n# Doc\n", 0)]
    [InlineData("\n# Doc\n\nAn optional summary.\n", 0)]
    [InlineData("\n# Doc\n\n## Details\n\nText.\n", 0)]
    [InlineData("\n# Doc\n\n- First item\n- Second item\n", 0)]
    [InlineData("\n## Details\n\nText.\n", 1)]
    [InlineData("\nText without a heading.\n", 1)]
    public void Title_IsAnH1_AndTheSummaryIsOptional(string body, int exit) =>
        Checked("guides/doc.md", Guide + body, exit, exit == 0 ? null : "title");

    [Theory]
    [Trait("Job", "contract: writing-docs.md Links (relative paths, no broken links, no absolute paths, no wikilinks) and Rules Enforced (Links)")]
    [InlineData("[Target](./target.md)", 0, null)]
    [InlineData("[Target](./target.md#section)", 0, null)]
    [InlineData("[Here](#doc)", 0, null)]
    [InlineData("[Nested](./deep/nested.md)", 0, null)]
    [InlineData("[Up](../reference/far.md)", 0, null)]
    [InlineData("[Top](../index.md)", 0, null)]
    [InlineData("[Web](https://example.com/page.md)", 0, null)]
    [InlineData("![Logo](./assets/logo.png)", 0, null)]
    [InlineData("[Missing](./missing.md)", 1, "./missing.md")]
    [InlineData("[Missing](../reference/missing.md)", 1, "../reference/missing.md")]
    [InlineData("[Anchor](./target.md#nowhere)", 1, "#nowhere")]
    [InlineData("[Here](#nowhere)", 1, "#nowhere")]
    [InlineData("![Gone](./assets/gone.png)", 1, "./assets/gone.png")]
    [InlineData("[Absolute](/dydo/guides/target.md)", 1, "/dydo/guides/target.md")]
    [InlineData("[Absolute](/guides/target.md)", 1, "/guides/target.md")]
    [InlineData("[No extension](./target)", 1, "./target")]
    [InlineData("[[target]]", 1, "[[target]]")]
    [InlineData("See `[Missing](./missing.md)` and `[[target]]`.", 0, null)]
    [InlineData("```md\n[Missing](./missing.md)\n[[target]]\n```", 0, null)]
    public void Links_AreRelativeAndResolve(string link, int exit, string? shown)
    {
        using var docs = new DocsCase();
        docs.Write("guides/target.md", Guide + "\n# Target\n\n## Section\n\nText.\n");
        docs.Write("guides/deep/nested.md", Guide + "\n# Nested\n");
        docs.Write("reference/far.md", "---\narea: reference\ntype: reference\n---\n\n# Far\n");
        docs.WriteFile("dydo/guides/assets/logo.png", "png");
        docs.Write("guides/doc.md", Guide + Body + "\n" + link + "\n");

        var (_, output) = docs.Expect(exit, "check");

        if (shown is null)
            Assert.DoesNotContain("doc.md", output);
        else
            Assert.Contains(shown, output);
    }

    [Theory]
    [Trait("Job", "contract: writing-docs.md Links (absolute paths and wikilinks are reported even when they name existing files)")]
    [InlineData("[Absolute](/guides/target.md)", "absolute")]
    [InlineData("[Absolute](/dydo/guides/target.md)", "absolute")]
    [InlineData("[[target]]", "wikilink")]
    public void ANonRelativeLink_IsNamedForWhatItIs(string link, string word)
    {
        using var docs = new DocsCase();
        docs.Write("guides/target.md", Guide + "\n# Target\n");
        docs.Write("guides/doc.md", Guide + Body + "\n" + link + "\n");

        var (_, output) = docs.Expect(1, "check");

        Assert.Contains(word, output, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    [Trait("Job", "trap: a link target Path.GetFullPath rejects (a NUL, or past 32,767 characters on Windows) stopped check with a tool error instead of a broken link, and hid the other docs' findings")]
    public void UnresolvableLinkTargets_AreBrokenLinks_AndTheCheckGoesOn()
    {
        using var docs = new DocsCase();
        var overlong = "./" + string.Concat(Enumerable.Repeat("segment/", 5000)) + "missing";
        docs.Write("guides/odd.md", Guide + Body + $"\n[Nul](./miss\0ing.md)\n[Long]({overlong}.md)\n![Shot]({overlong}.png)\n");
        docs.Write("guides/other.md", Guide + Body + "\n[Nowhere](./nowhere.md)\n");

        var (_, output) = docs.Expect(1, "check");

        Assert.Contains("./miss\0ing.md", output);
        Assert.Contains(overlong + ".md", output);
        Assert.Contains(overlong + ".png", output);
        Assert.Contains("./nowhere.md", output);
    }

    [Fact]
    [Trait("Job", "trap: a hub carrying the retired 'Auto-generated by dydo fix' banner was skipped, so its broken links passed check")]
    public void AHubWithTheRetiredGeneratedBanner_IsStillChecked()
    {
        using var docs = new DocsCase();
        docs.Write("index.md", "---\narea: general\ntype: hub\n---\n\n<!-- Auto-generated by 'dydo fix'. Do not edit - changes will be overwritten. -->\n\n# Index\n\n- [Gone](./guides/missing.md)\n");

        var (_, output) = docs.Expect(1, "check");

        Assert.Contains("./guides/missing.md", output);
    }

    [Theory]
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
    [Trait("Job", "contract: _future-features.md (the legacy shape binds records in the folder itself, nowhere else)")]
    [InlineData("project/future-features/nested/idea.md")]
    [InlineData("project/ideas/idea.md")]
    public void ADocumentOutsideTheFutureFeaturesFolder_IsNoRecord(string path) =>
        Checked(path, Idea + "\nNo sections.\n", 0, null);

    [Theory]
    [Trait("Job", "contract: dydo-commands-core.md dydo check (validates uncustomized foundation docs, as a warning)")]
    [InlineData("understand/about.md", "[Describe the project in 2-3 sentences]", 0, "about")]
    [InlineData("understand/architecture.md", "**Fill this in.**", 0, "architecture")]
    [InlineData("understand/about.md", "A real description.", 0, null)]
    public void AnUncustomizedFoundationDoc_IsAWarning(string path, string body, int exit, string? word)
    {
        using var docs = new DocsCase();
        docs.Write(path, $"---\narea: understand\ntype: context\n---\n\n# Page\n\n{body}\n");

        var (_, output) = docs.Expect(exit, "check");

        if (word is null)
            Assert.DoesNotContain(Path.GetFileName(path), output);
        else
            Assert.Contains(word, output, StringComparison.OrdinalIgnoreCase);
    }

    internal const string Idea = "---\narea: project\ntype: concept\nstatus: idea\n---\n\n# Idea\n";
    internal const string Promoted = "---\narea: project\ntype: concept\nstatus: promoted\n";
    internal const string Sections = "\n## Rationale\n\nWorth retaining.\n\n## Related\n\n[Decision](../decisions/001-one.md)\n";

    private static void Checked(string path, string text, int exit, string? word)
    {
        using var docs = new DocsCase();
        Checked(docs, path, text, exit, word);
    }

    private static void Checked(DocsCase docs, string path, string text, int exit, string? word)
    {
        docs.Write(path, text);

        var (_, output) = docs.Expect(exit, "check");

        if (word is null)
        {
            Assert.DoesNotContain(Path.GetFileName(path), output);
            return;
        }
        Assert.Contains(Path.GetFileName(path), output);
        Assert.Contains(word, output, StringComparison.OrdinalIgnoreCase);
    }
}
