namespace DynaDocs.Tests.Integration.Archive;

[Collection("Integration")]
public sealed class ArchiveBackslashNameTests : ArchiveCaseBase
{
    [SkippableTheory]
    [Trait("Job", "trap: DYD-1816 archive silently turns a literal Linux backslash into a directory separator")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DryRun_RefusesLiteralBackslashWithExistingParent(bool emptyDirectory)
    {
        Skip.IfNot(OperatingSystem.IsLinux(), "A file name holds a literal backslash only on Linux.");
        var tree = Worktree("topic");
        var parent = Directory.CreateDirectory(Path.Combine(tree, "a"));
        var literal = Path.Combine(tree, @"a\b");
        if (emptyDirectory)
            Directory.CreateDirectory(literal);
        else
        {
            File.WriteAllText(literal, "literal");
            File.WriteAllText(Path.Combine(parent.FullName, "b"), "nested");
        }

        var output = await DryRunKeepingEverything(tree, 2);

        Assert.Contains("literal backslash", output);
        Assert.Contains(@"a\b", output);
        Assert.DoesNotContain("Would archive", output);
    }

    [Fact]
    [Trait("Job", "trap: DYD-1816 refusing literal backslashes must still allow ordinary nested directories")]
    public async Task DryRun_AllowsOrdinaryNestedDirectory()
    {
        var tree = Worktree("topic");
        Directory.CreateDirectory(Path.Combine(tree, "a", "b"));

        Assert.Contains("Would archive", await DryRunKeepingEverything(tree, 0));
    }

    private async Task<string> DryRunKeepingEverything(string tree, int expectedExit)
    {
        var files = TreeState.Of(tree);
        var targets = Targets();

        var result = await DydoAsync("archive", "worktree", tree, "--dry-run");

        var output = result.Stdout + result.Stderr;
        Assert.True(result.ExitCode == expectedExit, $"exit {result.ExitCode}, expected {expectedExit}:\n{output}");
        Assert.Equal(files, TreeState.Of(tree));
        Assert.Equal(targets, Targets());
        Assert.False(Path.Exists(ArchiveRoot), $"Unexpected archive at {ArchiveRoot}");
        return output;
    }
}
