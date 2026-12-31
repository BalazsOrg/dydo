namespace DynaDocs.Tests.Machine.Clean;

using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanIgnoredPathTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("An ignored regular file with a build folder's name was discarded as build output")]
    [Trait("Job", "trap: DYD-4562 a file named obj went as build output even though it was ignored one file at a time")]
    public void AnIgnoredFileNamedObj_ComesBack()
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, ".gitignore", "obj\n");
        Write(tree, "obj", "only here\n");
        Write(tree, "notes", "notes\n");

        var (code, stdout, stderr) = _case.Clean(tree);

        Assert.True(code == 0 && stderr.Contains("ignored    obj", StringComparison.Ordinal), stdout + stderr);
        var (restored, output) = DydoCli.RunCombined("archive", "restore", Path.GetFileName(Assert.Single(_case.ArchiveEntries())));
        Assert.True(restored == 0, output);
        Assert.Equal("only here\n", File.ReadAllText(Path.Combine(tree, "obj")));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("An ignored folder replacing a tracked file hid work even in a clone inside it")]
    [Trait("Job", "trap: DYD-5198 an ignored folder that replaced a tracked file went without a word, including any clone inside it")]
    public void AnIgnoredFolderInPlaceOfAFile_IsCheckedAndNamed()
    {
        Write(_case.Main, "bin/tool", "tracked\n");
        Git(_case.Main, "add", "-f", "bin/tool");
        Commit(_case.Main, "track a tool");
        var tree = _case.AddWorktree("feature");
        File.Delete(Path.Combine(tree, "bin", "tool"));
        Write(tree, "bin/tool/main", "only here\n");
        var inside = Path.Combine(tree, "bin", "tool", "inside");
        Git(tree, "clone", "-q", _case.Origin, inside);
        Write(inside, "draft", "unsaved\n");

        var blocked = _case.Clean("--dry-run", tree);
        File.Delete(Path.Combine(inside, "draft"));
        var dry = _case.Clean("--dry-run", tree);
        var real = _case.Clean(tree);

        Assert.All(new[] { dry, real }, run => Assert.True(run.Code == 0 && run.Stderr.Contains("NOT KEPT   bin/tool/", StringComparison.Ordinal), run.Stdout + run.Stderr));
        Assert.False(Directory.Exists(tree));
        Assert.True(blocked.Code == 2 && blocked.Stdout.Contains("bin/tool/inside/", StringComparison.Ordinal), blocked.Stdout);
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("A clone in place of a tracked file hid unpushed commits")]
    [Trait("Job", "trap: DYD-5515 a clone replacing a tracked file disappeared with its unpushed work while clean said it was archived")]
    public void ACloneInPlaceOfATrackedFile_KeepsTheTreeUntilPushed()
    {
        var tree = _case.AddWorktree("feature");
        var clone = Path.Combine(tree, "readme.md");
        File.Delete(clone);
        Git(tree, "clone", "-q", _case.Origin, clone);
        Git(clone, "config", "user.name", "Test");
        Git(clone, "config", "user.email", "test@example.com");
        CommitFile(clone, "only", "unpublished\n");

        var dry = _case.Clean("--dry-run", tree);
        var real = _case.Clean(tree);

        Assert.All(new[] { dry, real }, run => Assert.True(run.Code == 2 && run.Stdout.Contains("readme.md/", StringComparison.Ordinal), run.Stdout + run.Stderr));
        Assert.Equal("unpublished\n", Git(clone, "show", "HEAD:only").Text);
        Git(clone, "push", "-q", "origin", "HEAD:refs/heads/saved");
        Git(clone, "fetch", "-q", "origin");
        var removed = _case.Clean(tree);
        Assert.True(removed.Code == 0 && removed.Stderr.Contains("NOT KEPT   readme.md/", StringComparison.Ordinal), removed.Stdout + removed.Stderr);
        Assert.False(Directory.Exists(tree));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("An unchanged tracked filename in Latin-1 kept every worktree")]
    [Trait("Job", "trap: DYD-5529 a tracked file whose name was not UTF-8 blocked cleanup even when Git held all its contents")]
    public void ATrackedFileWithALegacyName_KeepsTheTreeOnlyWhileEdited(bool inClone)
    {
        if (!OperatingSystem.IsLinux())
            return;
        var tree = _case.AddWorktree("feature");
        var folder = inClone ? Path.Combine(tree, "inside") : tree;
        if (inClone)
        {
            Git(tree, "clone", "-q", _case.Origin, folder);
            Git(folder, "config", "user.name", "Test");
            Git(folder, "config", "user.email", "test@example.com");
        }
        const string name = "caf$(printf '\\351').txt";
        Git(folder, "-c", $"alias.make=!echo committed > {name}", "make");
        try
        {
            Commit(folder, "legacy name");
            Git(folder, "push", "-q", "origin", "HEAD:refs/heads/saved");
            Git(folder, "fetch", "-q", "origin");
            Git(folder, "-c", $"alias.edit=!echo unsaved >> {name}", "edit");

            var kept = _case.Clean(tree);

            Assert.True(kept.Code == 2 && Directory.Exists(tree), kept.Stdout + kept.Stderr);
            Git(folder, "-c", $"alias.undo=!git restore -- {name}", "undo");
            var removed = _case.Clean(tree);
            Assert.True(removed.Code == 0 && !Directory.Exists(tree), removed.Stdout + removed.Stderr);
        }
        finally
        {
            if (Directory.Exists(folder))
                Git(folder, "-c", $"alias.rename=!mv {name} cafe.txt", "rename");
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("bin/")]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("A folder name that could not be decoded hid an entire clone")]
    [Trait("Job", "trap: DYD-5199 a clone below a non-UTF-8 folder went with all its work because the decoded name opened no such folder")]
    public void AFolderWhoseNameCannotBeRead_KeepsTheWorktree(string prefix)
    {
        if (!OperatingSystem.IsLinux())
            return;
        var tree = _case.AddWorktree("feature");
        var inside = Path.Combine(tree, prefix, "cafe", "inside");
        Git(tree, "clone", "-q", _case.Origin, inside);
        Write(inside, "draft", "unsaved\n");
        var name = prefix + "caf$(printf '\\351')";
        Git(tree, "-c", $"alias.rename=!mv {prefix}cafe {name}", "rename");
        try
        {
            var dry = _case.Clean("--dry-run", tree);
            var real = _case.Clean(tree);

            Assert.All(new[] { dry, real }, run => Assert.True(run.Code == 2 && run.Stdout.Contains("UTF-8", StringComparison.Ordinal), run.Stdout + run.Stderr));
        }
        finally
        {
            if (Directory.Exists(tree))
                Git(tree, "-c", $"alias.rename=!mv {name} {prefix}cafe", "rename");
        }
        Assert.Equal("unsaved\n", File.ReadAllText(Path.Combine(inside, "draft")));
    }
}
