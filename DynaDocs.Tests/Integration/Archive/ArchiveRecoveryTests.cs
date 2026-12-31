namespace DynaDocs.Tests.Integration.Archive;

using System.Diagnostics;
using System.Text.Json.Nodes;
using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveRecoveryTests : ArchiveCaseBase
{
    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("recovery (tips held only by refs/worktree, refs/bisect, refs/rewritten or the worktree's HEAD reflog come back under refs/dydo-restored)")]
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

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("recovery (unmerged index stages whose versions exist nowhere else come back exactly)")]
    [Trait("Job", "contract: DYD-1029 recovery (unmerged index stages whose versions exist nowhere else come back exactly)")]
    public async Task UnmergedStagesUniqueToTheIndex_ComeBackAfterTheSourceForgetsThem()
    {
        var tree = Worktree("topic");
        var blobs = UniqueBlobs(tree, "stage one only", "stage two only", "stage three only");
        StageConflict(tree, blobs);
        var stages = GitIn(tree, "ls-files", "--stage");

        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        var id = ArchiveIds().Single();
        CollectGarbage();
        Assert.All(blobs, oid => Assert.False(HoldsObject(oid), $"stage blob {oid} outlived the garbage collection"));
        (await DydoAsync("archive", "restore", id)).AssertSuccess();

        Assert.Equal(stages, GitIn(tree, "ls-files", "--stage"));
        Assert.Equal(["stage one only", "stage two only", "stage three only"], blobs.Select(oid => GitIn(tree, "cat-file", "blob", oid)));
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Trap("the old EveryResolveUndoStage row (three versions held only by resolve-undo come back, and checkout -m recreates the conflict)")]
    [Trait("Job", "trap: the old EveryResolveUndoStage row (three versions held only by resolve-undo come back, and checkout -m recreates the conflict)")]
    public async Task ResolveUndoVersions_ComeBack_AndRecreateTheConflict()
    {
        var (tree, blobs, undo) = ResolvedConflict();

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

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Trap("ResolveUndoBlobMissingFromProofPack (an otherwise valid pack containing only current stages cannot justify publication or deletion)")]
    [Trait("Job", "trap: ResolveUndoBlobMissingFromProofPack (an otherwise valid pack containing only current stages cannot justify publication or deletion)")]
    public async Task CurrentStagesAlone_DoNotProveTheResolvedConflict()
    {
        var (tree, blobs, undo) = ResolvedConflict();
        var before = Targets();
        var stages = GitIn(tree, "ls-files", "--stage").Split('\n').Select(line => line.Split(' ')[1]).ToArray();
        Assert.All(blobs, oid => Assert.DoesNotContain(oid, stages));
        GitWithInput(tree, string.Join('\n', stages) + "\n", "pack-objects", Path.Combine(Host.Scratch, "current"));
        var pack = Assert.Single(Directory.GetFiles(Host.Scratch, "current-*.pack"));
        var replaced = false;

        var result = await ArchiveWithAsync(new SafeDeleteDependencies
        {
            Checkpoint = step =>
            {
                if (step != "before-proof") return;
                var entry = Assert.Single(Directory.GetDirectories(ArchiveRoot));
                File.Copy(pack, Path.Combine(entry, "index-objects.pack"), overwrite: true);
                replaced = true;
            },
        }, "worktree", tree);

        Assert.True(replaced, result.Stdout + result.Stderr);
        Assert.Empty(ArchiveIds());
        Assert.Equal(before, Targets());
        Assert.Equal(undo, GitIn(tree, "ls-files", "--resolve-undo"));
        Assert.All(blobs, oid => Assert.True(HoldsObject(oid), $"lost resolve-undo blob {oid}"));
        result.AssertExitCode(2);
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Trap("ResolveUndoListingDisagreeingWithTheArchivedIndex (restore refuses before creating refs or a worktree)")]
    [Trait("Job", "trap: ResolveUndoListingDisagreeingWithTheArchivedIndex (restore refuses before creating refs or a worktree)")]
    public async Task UndoListingDisagreesWithIndex_RefusesBeforeRestoring()
    {
        var (tree, _, _) = ResolvedConflict();
        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        var id = Assert.Single(ArchiveIds());
        var path = Path.Combine(ArchiveRoot, id, "manifest.json");
        var manifest = JsonNode.Parse(File.ReadAllText(path))!;
        Assert.NotEmpty(manifest["resolveUndoEntries"]!.GetValue<string>());
        manifest["resolveUndoEntries"] = "";
        File.WriteAllText(path, manifest.ToJsonString());
        var before = State();

        var result = await DydoAsync("archive", "restore", id);

        Assert.Equal(before, State());
        Assert.False(Directory.Exists(tree), "the refused restore recreated the worktree");
        result.AssertExitCode(2);
    }

    private (string Tree, string[] Blobs, string Undo) ResolvedConflict()
    {
        var tree = Worktree("topic");
        var blobs = UniqueBlobs(tree, "unique ancestor", "unique ours", "unique theirs");
        StageConflict(tree, blobs);
        File.WriteAllText(Path.Combine(tree, "topic.txt"), "resolved working version\n");
        GitIn(tree, "add", "topic.txt");
        var undo = GitIn(tree, "ls-files", "--resolve-undo");
        Assert.All(blobs, oid => Assert.Contains(oid, undo));
        return (tree, blobs, undo);
    }

    private bool Holds(string commit) => GitRunner.Run(TestDir, "cat-file", "-e", commit + "^{commit}").Ok;

    private bool HoldsObject(string oid) => GitRunner.Run(TestDir, "cat-file", "-e", oid).Ok;

    private string[] UniqueBlobs(string tree, params string[] texts) =>
        [.. texts.Select((text, i) =>
        {
            var source = Path.Combine(Host.Scratch, $"blob-{i}");
            File.WriteAllText(source, text + "\n");
            return GitIn(tree, "hash-object", "-w", "--", source);
        })];

    private static void StageConflict(string tree, string[] blobs) =>
        GitWithInput(tree, $"0 {new string('0', 40)}\ttopic.txt\n" + string.Concat(blobs.Select((oid, i) => $"100644 {oid} {i + 1}\ttopic.txt\n")), "update-index", "--index-info");

    private static void GitWithInput(string tree, string entries, params string[] args)
    {
        var start = new ProcessStartInfo("git") { WorkingDirectory = tree, RedirectStandardInput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var arg in args)
            start.ArgumentList.Add(arg);
        using var process = Process.Start(start)!;
        process.StandardInput.Write(entries);
        process.StandardInput.Close();
        var error = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, $"git {string.Join(' ', args)} failed: {error}");
    }
}
