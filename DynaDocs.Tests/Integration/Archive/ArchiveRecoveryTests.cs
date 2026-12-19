namespace DynaDocs.Tests.Integration.Archive;

using System.Diagnostics;
using DynaDocs.Services;

/// <summary>
/// The sources of unique work a worktree archive must hold beyond its branch (DYD-1029; dydo archive in
/// dydo/reference/dydo-commands-worktrees.md: every reachable commit tip, the index, its unmerged stages
/// and resolve-undo). Each row makes its versions reachable from one source only, proves the source
/// repository has lost them after the archive and a garbage collection, and then restores them.
/// </summary>
[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveRecoveryTests : ArchiveCaseBase
{
    [Fact]
    [Trait("Job", "contract: DYD-1029 recovery (tips held only by refs/worktree, refs/bisect, refs/rewritten or the worktree's HEAD reflog come back under refs/dydo-restored)")]
    public async Task PerWorktreeRefsAndTheHeadReflog_AreRecoverableAfterTheSourceForgetsThem()
    {
        var tree = Worktree("topic");
        var primary = GitIn(tree, "rev-parse", "HEAD");
        var tips = new Dictionary<string, string>();
        foreach (var source in new[] { "refs/worktree/keep", "refs/bisect/bad", "refs/rewritten/step" })
        {
            tips[source] = GitIn(tree, "commit-tree", GitIn(tree, "rev-parse", "HEAD^{tree}"), "-p", primary, "-m", $"held only by {source}");
            GitIn(tree, "update-ref", source, tips[source]);
        }
        GitIn(tree, "switch", "-q", "--detach");
        GitIn(tree, "commit", "-q", "--allow-empty", "-m", "held only by the worktree's HEAD reflog");
        tips["logs/HEAD"] = GitIn(tree, "rev-parse", "HEAD");
        GitIn(tree, "switch", "-q", "topic");

        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        var id = ArchiveIds().Single();
        CollectGarbage();
        Assert.All(tips, tip => Assert.False(Holds(tip.Value), $"{tip.Key}'s commit outlived the garbage collection"));

        var list = await DydoAsync("archive", "list");
        (await DydoAsync("archive", "restore", id)).AssertSuccess();

        var recovered = Git("for-each-ref", "--format=%(objectname)", $"refs/dydo-restored/{id}/").Split('\n');
        Assert.All(tips, tip => Assert.Contains(tip.Value, recovered));
        Assert.All(tips, tip => Assert.True(Holds(tip.Value), $"{tip.Key}'s commit was not restored"));
        Assert.All(Git("for-each-ref", "--format=%(refname)", $"refs/dydo-restored/{id}/").Split('\n'), name => Assert.Contains(name, list.Stdout));
        Assert.Equal(primary, GitIn(tree, "rev-parse", "HEAD"));
    }

    [Fact]
    [Trait("Job", "contract: DYD-1029 recovery (unmerged index stages whose versions exist nowhere else come back exactly)")]
    public async Task UnmergedStagesUniqueToTheIndex_ComeBackAfterTheSourceForgetsThem()
    {
        var tree = Worktree("topic");
        var blobs = UniqueBlobs(tree, "stage one only", "stage two only", "stage three only");
        IndexInfo(tree, $"0 {new string('0', 40)}\ttopic.txt\n" + string.Concat(blobs.Select((oid, i) => $"100644 {oid} {i + 1}\ttopic.txt\n")));
        var stages = GitIn(tree, "ls-files", "--stage");

        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        var id = ArchiveIds().Single();
        CollectGarbage();
        Assert.All(blobs, oid => Assert.False(HoldsObject(oid), $"stage blob {oid} outlived the garbage collection"));
        (await DydoAsync("archive", "restore", id)).AssertSuccess();

        Assert.Equal(stages, GitIn(tree, "ls-files", "--stage"));
        Assert.Equal(["stage one only", "stage two only", "stage three only"], blobs.Select(oid => GitIn(tree, "cat-file", "blob", oid)));
    }

    [Fact]
    [Trait("Job", "trap: the old EveryResolveUndoStage row (three versions held only by resolve-undo come back, and checkout -m recreates the conflict)")]
    public async Task ResolveUndoVersions_ComeBack_AndRecreateTheConflict()
    {
        var tree = Worktree("topic");
        var blobs = UniqueBlobs(tree, "unique ancestor", "unique ours", "unique theirs");
        IndexInfo(tree, $"0 {new string('0', 40)}\ttopic.txt\n" + string.Concat(blobs.Select((oid, i) => $"100644 {oid} {i + 1}\ttopic.txt\n")));
        File.WriteAllText(Path.Combine(tree, "topic.txt"), "resolved working version\n");
        GitIn(tree, "add", "topic.txt");
        var undo = GitIn(tree, "ls-files", "--resolve-undo");
        Assert.All(blobs, oid => Assert.Contains(oid, undo));

        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        var id = ArchiveIds().Single();
        CollectGarbage();
        Assert.All(blobs, oid => Assert.False(HoldsObject(oid), $"resolve-undo blob {oid} outlived the garbage collection"));
        (await DydoAsync("archive", "restore", id)).AssertSuccess();

        Assert.Equal(undo, GitIn(tree, "ls-files", "--resolve-undo"));
        Assert.Equal(["unique ancestor", "unique ours", "unique theirs"], blobs.Select(oid => GitIn(tree, "cat-file", "blob", oid)));
        GitIn(tree, "checkout", "-m", "--", "topic.txt");
        Assert.Equal(undo, GitIn(tree, "ls-files", "--unmerged"));
    }

    private bool Holds(string commit) => GitRunner.Run(TestDir, "cat-file", "-e", commit + "^{commit}").Ok;

    private bool HoldsObject(string oid) => GitRunner.Run(TestDir, "cat-file", "-e", oid).Ok;

    // Blobs written to the object store and referenced by nothing yet, one per text.
    private string[] UniqueBlobs(string tree, params string[] texts) =>
        [.. texts.Select((text, i) =>
        {
            var source = Path.Combine(Host.Scratch, $"blob-{i}");
            File.WriteAllText(source, text + "\n");
            return GitIn(tree, "hash-object", "-w", "--", source);
        })];

    // git update-index --index-info, which reads its entries from standard input.
    private static void IndexInfo(string tree, string entries)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = tree, RedirectStandardInput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var arg in new[] { "update-index", "--index-info" })
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        process.StandardInput.Write(entries);
        process.StandardInput.Close();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"git update-index --index-info failed: {error}");
    }
}
