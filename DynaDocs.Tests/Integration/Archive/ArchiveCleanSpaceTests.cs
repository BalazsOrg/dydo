namespace DynaDocs.Tests.Integration.Archive;

using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveCleanSpaceTests : ArchiveCaseBase
{
    private const int Size = 3 * 1024 * 1024;

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("archive clean started a copy that the disk had no room for; twin: a copy that just fits is made")]
    [Trait("Job", "trap: DYD-3914, archive clean started a copy that the disk had no room for; twin: a copy that just fits is made")]
    public async Task AWorktreeWhoseWorkDoesNotFitTheDisk_Stays()
    {
        var tree = Worktree("topic");
        File.WriteAllBytes(Path.Combine(tree, "large.o"), new byte[Size]);
        var before = Targets();

        foreach (var dry in new[] { new[] { "--dry-run" }, [] })
        {
            var full = await CleanAsync(Size - 1, [.. dry, tree]);
            Assert.True(full.ExitCode == 2, full.Stdout);
            Assert.Contains($"skipped {tree}: its uncommitted work takes 3.0 MB, and the disk that holds the archive has 3.0 MB free", full.Stdout);
        }

        Assert.Equal(before, Targets());
        Assert.False(Directory.Exists(Path.Combine(ArchiveRoot, ".uncommitted")));
        Assert.True(File.Exists(Path.Combine(tree, "large.o")));
        var fits = await CleanAsync(Size, [tree]);
        fits.AssertSuccess();
        Assert.False(Directory.Exists(tree));
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Edge("a volume that cannot be told, as a network path on Windows, does not stop archive clean")]
    [Trait("Job", "edge: a volume that cannot be told, as a network path on Windows, does not stop archive clean")]
    public async Task AnUnknownVolume_DoesNotStopIt()
    {
        var tree = Worktree("topic");
        File.WriteAllText(Path.Combine(tree, "note.txt"), "work\n");

        var result = await ArchiveWithAsync(new SafeDeleteDependencies { Space = _ => throw new IOException("Cannot identify allocation volume") }, "clean", tree);

        result.AssertSuccess();
        Assert.False(Directory.Exists(tree));
    }

    private Task<CommandResult> CleanAsync(long free, string[] args) =>
        ArchiveWithAsync(new SafeDeleteDependencies { Space = _ => (free, free * 100) }, ["clean", .. args]);
}
