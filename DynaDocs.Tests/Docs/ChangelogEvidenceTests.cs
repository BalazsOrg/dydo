namespace DynaDocs.Tests.Docs;

using System.Text;
using DynaDocs.Commands;
using Dytest.TestTags;

public sealed class ChangelogEvidenceTests : IDisposable
{
    private const string Record = "---\narea: project\ntype: changelog\ndate: 2026-11-18\n---\n\n# Change\n\nA human-written account.\n";
    private readonly DocsCase _docs = new();

    public ChangelogEvidenceTests()
    {
        try
        {
            _docs.Write("guides/setup.md", DocsCase.Guide + "\n# Setup\n");
            _docs.Publish();
        }
        catch
        {
            _docs.Dispose();
            throw;
        }
    }

    public void Dispose() => _docs.Dispose();

    [Fact]
    [Feature("dydo"), IntegrationTest(typeof(GuardCommand)), Trap("a changelog refusal blamed a branch mismatch even on a clean, pushed branch")]
    [Trait("Job", "trap: DYD-4482 the PR guard blamed the branch for a tracked picture in the changelog")]
    public void ThePrGuard_NamesTheChangelogOnACleanPushedBranch()
    {
        _docs.Write("project/changelog/picture.png", "picture");
        _docs.Push("add picture");

        var (_, output) = _docs.Expect(2, "guard", "--command", "gh pr ready 12");

        Assert.Contains("BLOCKED: The changelog", output);
        Assert.Contains("picture.png", output);
        Assert.DoesNotContain("would not match the branch", output);
    }

    [Fact]
    [Feature("dydo"), IntegrationTest(typeof(CheckCommand)), Trap("a staged changelog problem was missing from the error count")]
    [Trait("Job", "trap: DYD-4485 check counted only document errors even when a staged changelog file failed")]
    public void TheSummary_CountsChangelogProblemsAlongsideDocumentErrors()
    {
        _docs.Write("project/changelog/picture.png", "picture");
        _docs.Write("project/changelog/logs/run.log", "log");
        _docs.Git("add", "dydo/project/changelog");
        _docs.Write("guides/broken.md", DocsCase.Guide + "\n# Broken\n\n[Gone](./gone.md)\n");

        var (_, scoped) = _docs.Expect(1, "check", "dydo/guides/setup.md");
        var (_, mixed) = _docs.Expect(1, "check", "dydo/guides");

        Assert.Contains("Found 2 errors", scoped);
        Assert.Contains("Found 3 errors", mixed);
    }

    [Fact]
    [Feature("dydo"), IntegrationTest(typeof(PrReadyCommand)), Trap("a non-UTF-8 record was called gate evidence even after conversion in the working tree")]
    [Trait("Job", "trap: DYD-4482 the refusal hid the encoding and the need to stage a converted changelog page")]
    public void AConvertedRecord_NeedsStaging()
    {
        const string relative = "dydo/project/changelog/record.md";
        const string text = Record + "\nKiadás.\n";
        _docs.WriteFile(relative, text, Encoding.Latin1);
        _docs.Git("add", relative);
        _docs.WriteFile(relative, text);

        foreach (var command in new[] { "check", "pr-ready" })
        {
            var (_, output) = _docs.Expect(1, command);
            Assert.Contains(relative, output);
            Assert.Contains("UTF-8", output);
            Assert.Contains("git add", output);
            Assert.DoesNotContain("gate evidence", output);
        }

        _docs.Git("add", relative);
        _docs.Expect(0, "check");
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("committed gate receipts in the changelog passed check and pr-ready, even under a check scoped elsewhere")]
    [Trait("Job", "trap: DYD-1206 committed gate receipts in the changelog passed check and pr-ready, even under a check scoped elsewhere")]
    [InlineData("gate.log", 0)]
    [InlineData("results.trx", 0)]
    [InlineData("receipt.tar.gz", 0)]
    [InlineData("receipt", 0)]
    [InlineData("receipt.md", 1)]
    [InlineData("invalid.md", 2)]
    [InlineData("artifacts/report.md", 0)]
    [InlineData("Coverage/report.md", 0)]
    [InlineData("evidence/report.md", 0)]
    [InlineData("LOGS/report.md", 0)]
    [InlineData("receipts/report.md", 0)]
    [InlineData("TestResults/report.md", 0)]
    public void ACommittedReceipt_IsRefusedByCheckAndPrReady(string name, int content)
    {
        var relative = "dydo/project/changelog/" + name;
        var path = _docs.At(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, content switch { 1 => [0, 1, 2], 2 => [255], _ => "gate output\n"u8.ToArray() });
        _docs.Push("commit gate evidence");

        var (_, check) = _docs.Expect(1, "check", "dydo/guides");
        var (_, ready) = _docs.Expect(1, "pr-ready");

        Assert.Contains(relative, check);
        Assert.Contains(relative, ready);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("changelog-evidence.md (regular, non-executable UTF-8 Markdown outside the reserved folders is a human record, allowed; ignored local output is not tracked evidence)")]
    [Trait("Job", "contract: changelog-evidence.md (regular, non-executable UTF-8 Markdown outside the reserved folders is a human record, allowed; ignored local output is not tracked evidence)")]
    [InlineData("record.md")]
    [InlineData("2026/2026-11-18/record.md")]
    [InlineData("notes/record.md")]
    public void AHumanRecordAndIgnoredLocalOutput_AreAllowed(string name)
    {
        _docs.WriteFile("dydo/project/changelog/" + name, Record);
        File.AppendAllText(_docs.At(".gitignore"), "local-output/\n");
        _docs.Push("human record");
        _docs.WriteFile("local-output/gate.log", "local receipt\n");

        _docs.Expect(0, "check");
        _docs.Expect(0, "pr-ready");
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("changelog-evidence.md (an executable Markdown file is rejected)")]
    [Trait("Job", "contract: changelog-evidence.md (an executable Markdown file is rejected)")]
    public void AnExecutableMarkdownFile_IsRefused()
    {
        _docs.WriteFile("dydo/project/changelog/record.md", Record);
        _docs.Git("add", "-A");
        _docs.Git("update-index", "--chmod=+x", "dydo/project/changelog/record.md");
        _docs.Git("commit", "-q", "-m", "executable record");
        _docs.Git("push", "-q");

        var (_, check) = _docs.Expect(1, "check");
        var (_, ready) = _docs.Expect(1, "pr-ready");

        Assert.Contains("dydo/project/changelog/record.md", check);
        Assert.Contains("dydo/project/changelog/record.md", ready);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("changelog-evidence.md (the check reads Git's index: deleting or replacing the working file does not hide a tracked receipt, a staged one counts, and a staged removal stops tracking it)")]
    [Trait("Job", "contract: changelog-evidence.md (the check reads Git's index: deleting or replacing the working file does not hide a tracked receipt, a staged one counts, and a staged removal stops tracking it)")]
    [InlineData("deleted", "gate.log", 1)]
    [InlineData("replaced", "receipt.md", 1)]
    [InlineData("staged", "gate.log", 1)]
    [InlineData("unstaged", "gate.log", 0)]
    public void TheCheck_ReadsTheIndex(string state, string name, int exit)
    {
        var relative = "dydo/project/changelog/" + name;
        var path = _docs.At(relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, [0, 1, 2]);
        if (state == "staged")
            _docs.Git("add", "-A");
        else
            _docs.Push("commit gate evidence");
        if (state == "deleted") File.Delete(path);
        if (state == "replaced") File.WriteAllText(path, Record);
        if (state == "unstaged") _docs.Git("rm", "-q", "--cached", relative);

        var (_, output) = _docs.Expect(exit, "check");

        Assert.Equal(exit == 1, output.Contains(relative));
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("changelog-evidence.md (the configured docs root's project/changelog/, not only the default)")]
    [Trait("Job", "contract: changelog-evidence.md (the configured docs root's project/changelog/, not only the default)")]
    public void TheConfiguredDocsRoot_IsChecked()
    {
        using var docs = new DocsCase("""{"version":1,"structure":{"root":"docs"},"scanExclude":["_system/.local/","agents/"]}""");
        Directory.Move(docs.Docs, docs.At("docs"));
        docs.WriteFile("docs/project/changelog/gate.log", "gate output\n");
        docs.Publish();

        var (_, check) = docs.Expect(1, "check");
        var (_, ready) = docs.Expect(1, "pr-ready");

        Assert.Contains("docs/project/changelog/gate.log", check);
        Assert.Contains("docs/project/changelog/gate.log", ready);
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("changelog-evidence.md (applies to a command run from a subdirectory)")]
    [Trait("Job", "contract: changelog-evidence.md (applies to a command run from a subdirectory)")]
    public void ACommandRunFromASubdirectory_IsRefused()
    {
        _docs.WriteFile("dydo/project/changelog/gate.log", "gate output\n");
        _docs.Push("commit gate evidence");
        Environment.CurrentDirectory = _docs.Doc("guides");

        var (_, check) = _docs.Expect(1, "check");
        var (_, ready) = _docs.Expect(1, "pr-ready");

        Assert.Contains("dydo/project/changelog/gate.log", check);
        Assert.Contains("dydo/project/changelog/gate.log", ready);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Trap("a project reached through a symbolic link, itself or its parent, hid committed evidence from check and pr-ready")]
    [Trait("Job", "trap: DYD-1206 a project reached through a symbolic link, itself or its parent, hid committed evidence from check and pr-ready")]
    [InlineData(false)]
    [InlineData(true)]
    public void ALinkedProjectPath_CannotHideEvidence(bool linkedParent)
    {
        _docs.WriteFile("dydo/project/changelog/gate.log", "gate output\n");
        _docs.Push("commit gate evidence");
        var alias = Path.Combine(_docs.Scratch, "alias");
        DirectoryLinks.Create(alias, linkedParent ? _docs.Scratch : _docs.Root);
        var project = linkedParent ? Path.Combine(alias, "project") : alias;

        var (_, check) = _docs.Expect(1, "check", "--root", project);
        var (_, ready) = _docs.Expect(1, "pr-ready", project);

        Assert.Contains("gate.log", check);
        Assert.Contains("gate.log", ready);
    }

    [Theory]
    [Feature("dydo.docs"), EndToEndTest, Contract("changelog-evidence.md (a nested repository without its own project is checked at its own dydo/project/changelog/, without the outer project's configuration)")]
    [Trait("Job", "contract: changelog-evidence.md (a nested repository without its own project is checked at its own dydo/project/changelog/, without the outer project's configuration)")]
    [InlineData(false)]
    [InlineData(true)]
    public void ANestedRepository_UsesItsOwnChangelog(bool receipt)
    {
        var tree = _docs.At("nested");
        Directory.CreateDirectory(Path.Combine(tree, "dydo", "project", "changelog"));
        File.WriteAllText(Path.Combine(tree, "dydo", "index.md"), DocsCase.Hub);
        if (receipt) File.WriteAllText(Path.Combine(tree, "dydo", "project", "changelog", "gate.log"), "gate output\n");
        _docs.Publish(tree, Path.Combine(_docs.Scratch, "nested-origin.git"));

        var (_, output) = _docs.Expect(receipt ? 1 : 0, "pr-ready", tree);

        Assert.Equal(receipt, output.Contains("dydo/project/changelog/gate.log"));
    }

    [Fact]
    [Feature("dydo.docs"), EndToEndTest, Contract("changelog-evidence.md (a project's own docs root linked into another repository is still refused)")]
    [Trait("Job", "contract: changelog-evidence.md (a project's own docs root linked into another repository is still refused)")]
    public void OwnDocsLinkedIntoAnotherRepository_AreRefused()
    {
        var other = _docs.At("other");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "dydo.json"), "{}");
        File.WriteAllText(Path.Combine(other, ".gitignore"), "/dydo/\n");
        _docs.Publish(other, Path.Combine(_docs.Scratch, "other-origin.git"));
        DirectoryLinks.Create(Path.Combine(other, "dydo"), _docs.Docs);

        var (_, output) = _docs.Expect(1, "pr-ready", other);

        Assert.Contains("docs root", output);
    }
}
