namespace DynaDocs.Tests.Integration.Archive;

using System.Text.Json.Nodes;
using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveOwnDeletionTests : LiveGitHubCaseBase
{
    private const string WorktreeStep = "before-worktree-delete";
    private const string LocalStep = "before-local-delete";

    public static TheoryData<string, bool> AfterOwnDeletion => Cross(
        "the ref is recreated at its old commit", "the ref is recreated at another commit", "the repository gained a fork",
        "GitHub's lookup fails", "an open PR is now based on topic", "an open PR now uses topic as its head",
        "GitHub still shows the deleted ref");

    public static TheoryData<string, bool> InitiallyAbsent => Cross(
        "the ref appears", "the repository gained a fork", "the repository became a fork",
        "an open PR now uses topic as its head", "an open PR is now based on topic", "GitHub's lookup fails");

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (after its own leased deletion, a recreated ref even at the old OID, changed metadata, a failed lookup, a new PR, or GitHub still showing the ref stops the remaining deletions and keeps the complete archive; the recreated ref is never deleted); trap: the old AfterOwnDeletion_ApiRefSurvivesWhileGitIsAbsent (the own-deletion receipt accepts only GitHub's absence of the ref)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (after its own leased deletion, a recreated ref even at the old OID, changed metadata, a failed lookup, a new PR, or GitHub still showing the ref stops the remaining deletions and keeps the complete archive; the recreated ref is never deleted); trap: the old AfterOwnDeletion_ApiRefSurvivesWhileGitIsAbsent (the own-deletion receipt accepts only GitHub's absence of the ref)")]
    [MemberData(nameof(AfterOwnDeletion))]
    public async Task ChangeAfterItsOwnDeletion_StopsTheRest_AndKeepsTheArchive(string change, bool worktree)
    {
        var (tip, tree) = LiveTopic(worktree);
        var step = worktree ? WorktreeStep : LocalStep;
        var main = Git("rev-parse", "main");
        string? recreated = null;

        var result = await RunAsync(step, () =>
        {
            Assert.Null(RemoteTopic());
            switch (change)
            {
                case "the ref is recreated at its old commit": PushElsewhere(recreated = tip); break;
                case "the ref is recreated at another commit": PushElsewhere(recreated = main); break;
                case "GitHub still shows the deleted ref":
                    foreach (var kind in new[] { "heads", "own" })
                        GitHub.AnswerAbsent(kind, "first", FakeGitHub.Listing(RepoId, Slug, "topic", tip, kind == "heads", Last([])));
                    break;
                default: Change(change); break;
            }
        }, Target(tree));

        AssertStoppedWithTheArchive(result, step, change);
        Assert.Equal(recreated, RemoteTopic());
        AssertLocalKept(tip, tree);
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (an initially absent ref needs closed-world authority and own listings proving no PR uses the name at every check; a change at a later step keeps the local targets, and nothing is pushed)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (an initially absent ref needs closed-world authority and own listings proving no PR uses the name at every check; a change at a later step keeps the local targets, and nothing is pushed)")]
    [MemberData(nameof(InitiallyAbsent))]
    public async Task InitiallyAbsentRef_ChangeAtALaterStep_KeepsTheLocalTargets(string change, bool worktree)
    {
        var (tip, tree) = LiveLocalTopic(worktree);
        var step = worktree ? WorktreeStep : LocalStep;
        File.Delete(Host.SshLog);

        var result = await RunAsync(step, () =>
        {
            if (change == "the ref appears")
                Git("push", "-q", Bare, "refs/heads/topic:refs/heads/topic");
            else
                Change(change);
        }, Target(tree));

        AssertStoppedWithTheArchive(result, step, change);
        Assert.Equal(change == "the ref appears" ? tip : null, RemoteTopic());
        Assert.False(Pushed(), $"{change}: the run pushed");
        AssertLocalKept(tip, tree);
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (an initially absent ref proved unused at every check: the run completes with no push)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (an initially absent ref proved unused at every check: the run completes with no push)")]
    [InlineData(false, "public")]
    [InlineData(true, "private")]
    public async Task InitiallyAbsentRef_UnchangedAtEveryStep_IsArchivedWithoutAPush(bool worktree, string visibility)
    {
        var (_, tree) = LiveLocalTopic(worktree, visibility);
        File.Delete(Host.SshLog);

        var result = await WatchAsync(_ => { }, Target(tree));

        result.AssertSuccess();
        Assert.Contains(LocalStep, Reached);
        Assert.Null(Ref("refs/heads/topic"));
        Assert.Null(RemoteTopic());
        Assert.False(Pushed(), "the run pushed");
        Assert.Single(ArchiveIds());
    }

    private void Change(string change)
    {
        switch (change)
        {
            case "the repository gained a fork": Metadata(forks: 1); break;
            case "the repository became a fork": Metadata(fork: true); break;
            case "GitHub's lookup fails":
                foreach (var kind in new[] { "heads", "own" })
                {
                    GitHub.AnswerBytes(kind, "first", "{}"u8.ToArray(), exit: 1);
                    GitHub.AnswerAbsent(kind, "first", new JsonObject());
                }
                break;
            case "an open PR is now based on topic": LiveOwn([Pull("PR_1", "work", "topic")]); break;
            case "an open PR now uses topic as its head": LiveOwn([Pull("PR_1", "topic", "main")]); break;
            default: throw new ArgumentException($"no such change: {change}", nameof(change));
        }
    }

    private static TheoryData<string, bool> Cross(params string[] changes)
    {
        var rows = new TheoryData<string, bool>();
        foreach (var change in changes)
        {
            rows.Add(change, false);
            rows.Add(change, true);
        }
        return rows;
    }
}
