namespace DynaDocs.Tests.Docs;

public sealed class ExplainsAndEvidenceTests : IDisposable
{
    private readonly DocsCase _docs = new();

    public ExplainsAndEvidenceTests()
    {
        try
        {
            WriteCode("Services/Auth/Login.cs");
            WriteCode("Services/Auth/Nested/Keys.cs");
            WriteCode("Services/Other.cs");
            WriteDoc("Services/Auth/**");
            _docs.Write("guides/setup.md", DocsCase.Guide + "\n# Setup\n");
            _docs.Publish();
            DocsCase.Git(_docs.Root, "branch", "base");
            DocsCase.Git(_docs.Root, "update-ref", "refs/remotes/origin/base", "HEAD");
            DocsCase.Git(_docs.Root, "symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/base");
        }
        catch
        {
            _docs.Dispose();
            throw;
        }
    }

    public void Dispose() => _docs.Dispose();

    [Theory]
    [Trait("Job", "contract: DR 072 rule 7 (a descriptive doc declares the code paths it explains in frontmatter; a declaration that names no path is an error)")]
    [InlineData("[]")]
    [InlineData("[Services/Auth/**,]")]
    [InlineData("[Services/Auth/**")]
    [InlineData("{path: Services/Auth/**}")]
    [InlineData("[Services/Auth/**, null]")]
    [InlineData("\n  - Services/Auth/**\n  - 42")]
    [InlineData("../Services/**")]
    [InlineData("/Services/**")]
    [InlineData("[Services/[Auth/**]")]
    public void AMalformedDeclaration_IsAnError(string declaration)
    {
        WriteDoc(declaration);

        var (_, output) = _docs.Expect(1, "check");

        Assert.Contains("explains", output);
    }

    [Theory]
    [Trait("Job", "contract: DR 072 rule 7 (each declared path is code the doc explains, so a glob matching no file is an error)")]
    [InlineData("[Services/Auth/**, Missing/**/*.cs]", "Missing/**/*.cs")]
    [InlineData("[Services/Auth/**, Services?Other.cs]", "Services?Other.cs")]
    [InlineData("Services/Gone/**", "Services/Gone/**")]
    public void AGlobMatchingNoFile_IsAnError(string declaration, string shown)
    {
        WriteDoc(declaration);

        var (_, output) = _docs.Expect(1, "check");

        Assert.Contains(shown, output);
    }

    [Theory]
    [Trait("Job", "contract: DR 072 rule 7 (a scalar, a flow list, a block list, quoted or with a ./ prefix, each declares paths)")]
    [InlineData("Services/Auth/**")]
    [InlineData("'./Services/Auth/**/*.cs'")]
    [InlineData("[\"Services/Auth/*.cs\", 'Services/Auth/Nested/Keys.c?']")]
    [InlineData("\n  - 'Services/Auth/**/*.cs' # recursive\n  - Services/Other.cs")]
    public void AValidDeclaration_Passes(string declaration)
    {
        WriteDoc(declaration);

        var (_, output) = _docs.Expect(0, "check");

        Assert.DoesNotContain("explains", output);
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-core.md dydo check --base (a change to declared paths without the doc warns, naming doc and paths, exit unchanged; updating the doc clears it)")]
    public void CheckBase_WarnsUntilTheDocIsUpdated()
    {
        WriteCode("Services/Auth/Login.cs", "changed");

        var (_, changed) = _docs.Expect(0, "check", "--base", "base");
        File.AppendAllText(Doc, "\nStill holds.\n");
        var (_, updated) = _docs.Expect(0, "check", "--base", "base");

        Assert.Contains("dydo/reference/auth.md", changed);
        Assert.Contains("Services/Auth/Login.cs", changed);
        Assert.DoesNotContain("Services/Auth/Login.cs", updated);
    }

    [Theory]
    [Trait("Job", "contract: dydo-commands-core.md dydo check --base and dydo-commands-delivery.md dydo pr-ready --base (a base that cannot be compared warns and does not block)")]
    [InlineData("check")]
    [InlineData("pr-ready")]
    public void AMissingBase_WarnsWithoutBlocking(string command)
    {
        var (_, output) = _docs.Expect(0, command, "--base", "refs/heads/missing-explains-base");

        Assert.Contains("explains", output);
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-delivery.md dydo pr-ready --base (warns for every changed explained path, deleted and renamed ones too, naming the doc; readiness is unchanged)")]
    public void PrReady_WarnsForEveryTouchedPath_WithoutBlocking()
    {
        DocsCase.Git(_docs.Root, "mv", "Services/Auth/Login.cs", "Services/Moved.cs");
        File.Delete(_docs.At("Services/Auth/Nested/Keys.cs"));
        _docs.Push("move and delete explained code");

        var (_, output) = _docs.Expect(0, "pr-ready", "--base", "base");

        Assert.Contains("dydo/reference/auth.md", output);
        Assert.Contains("Services/Auth/Login.cs", output);
        Assert.Contains("Services/Auth/Nested/Keys.cs", output);
    }

    [Theory]
    [Trait("Job", "contract: dydo-commands-delivery.md dydo pr-ready (no warning when the doc changed with its code, or when the code it explains is untouched; the default base is origin/HEAD)")]
    [InlineData(true)]
    [InlineData(false)]
    public void PrReady_IsQuietWhenNothingExplainedIsStale(bool explained)
    {
        WriteCode(explained ? "Services/Auth/Login.cs" : "Services/Other.cs", "changed");
        if (explained) File.AppendAllText(Doc, "\nStill holds.\n");
        _docs.Push("change");

        var (_, output) = _docs.Expect(0, "pr-ready");

        Assert.DoesNotContain("auth.md", output);
    }

    [Theory]
    [Trait("Job", "trap: DYD-1206 committed gate receipts in the changelog passed check and pr-ready, even under a check scoped elsewhere")]
    [InlineData("gate.log", 0)]
    [InlineData("results.trx", 0)]
    [InlineData("receipt.tar.gz", 0)]
    [InlineData("receipt", 0)]
    [InlineData("receipt.md", 1)]
    [InlineData("invalid.md", 2)]
    [InlineData("evidence/report.md", 0)]
    [InlineData("Coverage/report.md", 0)]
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

    [Fact]
    [Trait("Job", "contract: changelog-evidence.md (the check reads Git's index: deleting the working file does not hide a tracked receipt)")]
    public void ADeletedWorkingFile_DoesNotHideATrackedReceipt()
    {
        _docs.WriteFile("dydo/project/changelog/gate.log", "gate output\n");
        _docs.Push("commit gate evidence");
        File.Delete(_docs.At("dydo/project/changelog/gate.log"));

        var (_, output) = _docs.Expect(1, "check");

        Assert.Contains("dydo/project/changelog/gate.log", output);
    }

    [Fact]
    [Trait("Job", "contract: changelog-evidence.md (a human-written Markdown record is allowed; ignored local output is not tracked evidence)")]
    public void AHumanRecordAndIgnoredLocalOutput_AreAllowed()
    {
        _docs.Write("project/changelog/record.md", "---\narea: project\ntype: changelog\ndate: 2026-11-18\n---\n\n# Change\n\nA human-written account.\n");
        File.AppendAllText(_docs.At(".gitignore"), "local-output/\n");
        _docs.Push("human record");
        _docs.WriteFile("local-output/gate.log", "local receipt\n");

        _docs.Expect(0, "check");
        _docs.Expect(0, "pr-ready");
    }

    [Theory]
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
    [Trait("Job", "contract: changelog-evidence.md (a nested repository without its own project is checked at its own dydo/project/changelog/, without the outer project's configuration)")]
    [InlineData(false)]
    [InlineData(true)]
    public void ANestedRepository_UsesItsOwnChangelog(bool receipt)
    {
        using var nested = new DocsCase(name: "nested");
        File.Delete(nested.At("dydo.json"));
        var tree = Path.Combine(_docs.Root, "nested");
        Directory.Move(nested.Root, tree);
        Environment.CurrentDirectory = _docs.Root;
        Publish(tree);
        if (receipt)
        {
            Directory.CreateDirectory(Path.Combine(tree, "dydo", "project", "changelog"));
            File.WriteAllText(Path.Combine(tree, "dydo", "project", "changelog", "gate.log"), "gate output\n");
            Commit(tree);
        }

        var (_, output) = _docs.Expect(receipt ? 1 : 0, "pr-ready", tree);

        Assert.Equal(receipt, output.Contains("dydo/project/changelog/gate.log"));
    }

    [Fact]
    [Trait("Job", "contract: changelog-evidence.md (a project's own docs root linked into another repository is still refused)")]
    public void OwnDocsLinkedIntoAnotherRepository_AreRefused()
    {
        var other = Path.Combine(_docs.Root, "other");
        Directory.CreateDirectory(other);
        File.WriteAllText(Path.Combine(other, "dydo.json"), "{}");
        File.WriteAllText(Path.Combine(other, ".gitignore"), "/dydo/\n");
        Publish(other);
        DirectoryLinks.Create(Path.Combine(other, "dydo"), _docs.Docs);

        var (_, output) = _docs.Expect(1, "pr-ready", other);

        Assert.Contains("docs root", output);
    }

    private string Doc => _docs.Doc("reference/auth.md");

    private void WriteDoc(string declaration) => _docs.Write("reference/auth.md",
        $"---\narea: reference\ntype: reference\nexplains: {declaration}\n---\n\n# Authentication\n\nThe login flow.\n");

    private void WriteCode(string path, string text = "seed") => _docs.WriteFile(path, text);

    private void Publish(string tree)
    {
        var origin = tree + "-origin.git";
        DocsCase.Git(_docs.Scratch, "init", "-q", "--bare", "-b", "master", origin);
        DocsCase.Git(tree, "init", "-q", "-b", "feature");
        DocsCase.Git(tree, "config", "user.name", "Test");
        DocsCase.Git(tree, "config", "user.email", "test@example.com");
        DocsCase.Git(tree, "config", "commit.gpgsign", "false");
        DocsCase.Git(tree, "config", "core.hooksPath", Path.Combine(_docs.Scratch, "no-hooks"));
        DocsCase.Git(tree, "remote", "add", "origin", origin);
        Commit(tree);
    }

    private static void Commit(string tree)
    {
        DocsCase.Git(tree, "add", "-A");
        DocsCase.Git(tree, "commit", "-q", "-m", "change");
        DocsCase.Git(tree, "push", "-q", "-u", "origin", "feature");
    }
}
