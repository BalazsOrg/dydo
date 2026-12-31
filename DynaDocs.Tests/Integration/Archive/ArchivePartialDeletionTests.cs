namespace DynaDocs.Tests.Integration.Archive;

using System.Text.RegularExpressions;
using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed partial class ArchivePartialDeletionTests : LiveGitHubCaseBase
{
    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive and archive list (after a stop that follows the remote deletion: the report names what remains, list shows the complete entry's progress and tip mapping, and the retained entry restores the remote's lost commit)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive and archive list (after a stop that follows the remote deletion: the report names what remains, list shows the complete entry's progress and tip mapping, and the retained entry restores the remote's lost commit)")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AStopAfterTheRemoteDeletion_IsReportedListedAndRecoverable(bool worktree)
    {
        var (tip, tree) = LiveTopic(worktree);
        var remote = RemoteOnlyCommit(tip, "pushed from elsewhere");
        PushElsewhere(remote);
        var step = worktree ? "before-worktree-delete" : "before-local-delete";
        var moved = tip;

        var result = await RunAsync(step, () =>
            Git("update-ref", "refs/heads/topic", moved = Git("commit-tree", Git("rev-parse", "topic^{tree}"), "-p", tip, "-m", "late")), Target(tree));

        AssertStoppedWithTheArchive(result, step, "topic moved after the remote deletion");
        var id = ArchiveIds().Single();
        var entry = Path.Combine(ArchiveRoot, id);
        Assert.Contains($"Partial/refused deletion: remote deleted; worktree/local branch retained; verified archive retained at {entry}", result.Stdout);
        Assert.Contains($"Remaining local={moved}; worktreeExists={worktree}", result.Stdout);
        Assert.Null(RemoteTopic());

        var list = await DydoAsync("archive", "list");
        list.AssertSuccess();
        Assert.Matches($@"(?m)^{id}: {Regex.Escape(tree ?? "topic")}; created \S+; expires \S+; complete=True; remote deleted; worktree/local branch retained$", list.Stdout);
        var tips = TipLine().Matches(list.Stdout).Where(m => m.Groups["bundle"].Value.Contains($"/{id}/")).ToList();
        var lost = Assert.Single(tips, m => m.Groups["oid"].Value == remote);
        Assert.Equal($"refs/dydo-archive-staging/{id}/{lost.Groups["tip"].Value}", lost.Groups["bundle"].Value);
        Assert.Equal($"refs/dydo-restored/{id}/{lost.Groups["tip"].Value}", lost.Groups["restore"].Value);

        CollectGarbage();
        Assert.False(Holds(remote), "the remote's commit outlived its deletion and the garbage collection");
        string[] elsewhere = worktree ? ["--path", Path.Combine(Host.Scratch, "recovered")] : [];
        (await DydoAsync(["archive", "restore", id, "--branch", "recovered", .. elsewhere])).AssertSuccess();

        Assert.Equal(remote, Ref(lost.Groups["restore"].Value));
        Assert.Equal(tip, Ref("refs/heads/recovered"));
        Assert.Equal(moved, Ref("refs/heads/topic"));
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md archive list (an entry a run left unpublished is listed as incomplete and retained, beside the complete ones)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md archive list (an entry a run left unpublished is listed as incomplete and retained, beside the complete ones)")]
    public async Task AnUnpublishedEntry_IsListedAsIncomplete()
    {
        var (tip, tree) = LiveLocalTopic(worktree: true);
        var result = await ArchiveWithAsync(new SafeDeleteDependencies
        {
            Checkpoint = name =>
            {
                if (name == "before-proof")
                    File.AppendAllText(Directory.EnumerateFiles(ArchiveRoot, "*", SearchOption.AllDirectories).First(f => f.Contains("git-inputs") || f.EndsWith("commits.bundle")), "# damaged\n");
            },
        }, "worktree", tree!);
        Assert.True(result.ExitCode == 2, $"exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        var hidden = Path.GetFileName(Assert.Single(Directory.GetDirectories(ArchiveRoot)));
        Assert.StartsWith(".incomplete-", hidden);

        var list = await DydoAsync("archive", "list");

        list.AssertSuccess();
        Assert.Contains($"{hidden}: incomplete/unpublished; retained", list.Stdout);
        Assert.True(Directory.Exists(Path.Combine(ArchiveRoot, hidden)), "list removed the incomplete entry");
        AssertLocalKept(tip, tree);
    }

    [GeneratedRegex(@"(?m)^  (?<tip>tip-\d{4}) (?<oid>[0-9a-f]{40,64}) bundle=(?<bundle>\S+) restore=(?<restore>\S+) \(")]
    private static partial Regex TipLine();
}
