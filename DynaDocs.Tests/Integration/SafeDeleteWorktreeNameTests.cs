namespace DynaDocs.Tests.Integration;

[Collection("Integration")]
public sealed class SafeDeleteWorktreeNameTests
{
    [Theory]
    [Trait("Job", "trap: DYD-1816 archive silently turns a literal Linux backslash into a directory separator")]
    [InlineData(true)]
    [InlineData(false)]
    public void DryRun_RefusesLiteralBackslashWithExistingParent(bool emptyDirectory)
    {
        if (!OperatingSystem.IsLinux()) return;
        using var fixture = new SafeDeleteTests();
        fixture.AddTree();
        var parent = Directory.CreateDirectory(Path.Combine(fixture.Tree, "a"));
        var literal = Path.Combine(fixture.Tree, @"a\b");
        if (emptyDirectory)
            Directory.CreateDirectory(literal);
        else
        {
            File.WriteAllText(literal, "literal");
            File.WriteAllText(Path.Combine(parent.FullName, "b"), "nested");
        }

        AssertDryRunRetainsWorktree(fixture, 2);
        Assert.Contains("literal backslash", fixture.Output);
        Assert.Contains(@"a\b", fixture.Output);
        Assert.DoesNotContain("Would archive", fixture.Output);
    }

    [Fact]
    [Trait("Job", "trap: DYD-1816 refusing literal backslashes must still allow ordinary nested directories")]
    public void DryRun_AllowsOrdinaryNestedDirectory()
    {
        using var fixture = new SafeDeleteTests();
        fixture.AddTree();
        Directory.CreateDirectory(Path.Combine(fixture.Tree, "a", "b"));

        AssertDryRunRetainsWorktree(fixture, 0);
        Assert.Contains("Would archive", fixture.Output);
    }

    private static void AssertDryRunRetainsWorktree(SafeDeleteTests fixture, int expectedExit)
    {
        var entries = Snapshot(fixture.Tree);
        var refs = SafeDeleteTests.Git(fixture.Main, "show-ref");
        var registration = SafeDeleteTests.Git(fixture.Main, "worktree", "list", "--porcelain");

        var exit = fixture.Run("worktree", fixture.Tree, "--dry-run");

        Assert.True(exit == expectedExit, $"exit {exit}, expected {expectedExit}:\n{fixture.Output}");
        Assert.Equal(entries, Snapshot(fixture.Tree));
        Assert.Equal(refs, SafeDeleteTests.Git(fixture.Main, "show-ref"));
        Assert.Equal(registration, SafeDeleteTests.Git(fixture.Main, "worktree", "list", "--porcelain"));
        Assert.False(Path.Exists(fixture.ArchiveRoot), $"Unexpected archive at {fixture.ArchiveRoot}");
    }

    private static (string Name, string? Bytes)[] Snapshot(string root) =>
        Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(path => (Path.GetRelativePath(root, path),
                Directory.Exists(path) ? null : Convert.ToHexString(File.ReadAllBytes(path))))
            .ToArray();
}
