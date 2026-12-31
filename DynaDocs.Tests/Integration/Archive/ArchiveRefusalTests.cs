namespace DynaDocs.Tests.Integration.Archive;

using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class ArchiveRefusalTests : ArchiveCaseBase
{
    private const string LfsPointer = "version https://git-lfs.github.com/spec/v1\noid sha256:4d7a214614ab2935c943f9e0ff69d22eadbb8f32b1258daaa5e2ca24d17e2393\nsize 12345\n";

    public static TheoryData<string> Unsupported =>
    [
        "merge in progress", "cherry-pick in progress", "rebase in progress", "bisect in progress", "index lock held",
        "shallow history", "partial clone", "borrowed objects", "sparse checkout", "split index", "replace refs",
        "gitlink in the index", "gitlink in history", "LFS pointer in history", "initialized nested repository",
        "bare repository inside the worktree", "special file", "hard link", "extended attribute",
        "reserve the volume cannot keep", "negative reserve percent", "negative reserve bytes",
    ];

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (unsupported state refuses before deletion; configuration.md archive reserve)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (unsupported state refuses before deletion; configuration.md archive reserve)")]
    [MemberData(nameof(Unsupported))]
    public async Task UnsupportedState_IsRefusedBeforeDeletion(string state)
    {
        var (repository, args, tree) = Arrange(state);
        var files = tree != null ? TreeState.Of(tree) : null;
        var before = TargetsIn(repository);

        var result = await DydoInAsync(repository, args);

        Assert.True(result.ExitCode == 2, $"{state}: exit {result.ExitCode}\n{result.Stdout}{result.Stderr}");
        Assert.Equal(before, TargetsIn(repository));
        if (files != null)
            Assert.Equal(files, TreeState.Of(tree!));
        Assert.Empty(PublishedIn(repository));
    }

    [SkippableFact]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (compare-and-swap local delete; a later failure keeps the verified archive and exits 2)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (compare-and-swap local delete; a later failure keeps the verified archive and exits 2)")]
    public async Task BranchMovedAfterItWasArchived_IsKept_AndTheArchiveStays()
    {
        Branch("topic");
        var moved = Git("rev-parse", "main");
        var dependencies = new SafeDeleteDependencies
        {
            Checkpoint = name => { if (name == "before-local-delete") Git("update-ref", "refs/heads/topic", moved); },
        };

        var result = await ArchiveWithAsync(dependencies, "branch", "topic");

        result.AssertExitCode(2);
        Assert.Equal(moved, Ref("refs/heads/topic"));
        var id = Assert.Single(ArchiveIds());
        var list = await DydoAsync("archive", "list");
        Assert.Contains(id, list.Stdout);
    }

    [SkippableTheory]
    [Feature("dydo.archive"), IntegrationTest(typeof(DynaDocs.Commands.ArchiveCommand)), Contract("dydo-commands-worktrees.md dydo archive (final snapshot rechecks: work written during the archive stops the removal and is kept)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (final snapshot rechecks: work written during the archive stops the removal and is kept)")]
    [InlineData("before-proof")]
    [InlineData("before-worktree-delete")]
    public async Task WorkWrittenWhileArchiving_StopsTheRemoval_AndIsKept(string step)
    {
        var tree = Worktree("topic");
        var tip = Git("rev-parse", "refs/heads/topic");
        var late = Path.Combine(tree, "late.txt");
        var dependencies = new SafeDeleteDependencies
        {
            Checkpoint = name => { if (name == step) File.WriteAllText(late, "written while archiving\n"); },
        };

        var result = await ArchiveWithAsync(dependencies, "worktree", tree);

        result.AssertExitCode(2);
        Assert.Equal("written while archiving\n", File.ReadAllText(late));
        Assert.Equal(tip, Ref("refs/heads/topic"));
        Assert.Contains(tree, Git("worktree", "list", "--porcelain"));
    }

    private (string Repository, string[] Args, string? Tree) Arrange(string state)
    {
        switch (state)
        {
            case "merge in progress":
                return Conflicted("merge", "rival");
            case "cherry-pick in progress":
                return Conflicted("cherry-pick", "rival");
            case "rebase in progress":
                return Conflicted("rebase", "rival");
            case "bisect in progress":
            {
                var tree = Worktree("topic");
                GitIn(tree, "bisect", "start");
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            case "index lock held":
            {
                var tree = Worktree("topic");
                File.WriteAllText(Path.Combine(GitIn(tree, "rev-parse", "--absolute-git-dir"), "index.lock"), "");
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            case "shallow history":
            {
                Commit("second.txt", "second\n", "second");
                var clone = Path.Combine(Host.Scratch, "shallow");
                GitIn(Host.Scratch, "clone", "-q", "--depth", "1", new Uri(TestDir).AbsoluteUri, clone);
                return BranchIn(clone);
            }
            case "partial clone":
            {
                var bare = Path.Combine(Host.Scratch, "filtered.git");
                GitIn(Host.Scratch, "clone", "-q", "--bare", TestDir, bare);
                GitIn(bare, "config", "uploadpack.allowFilter", "true");
                var clone = Path.Combine(Host.Scratch, "partial");
                GitIn(Host.Scratch, "clone", "-q", "--filter=blob:none", new Uri(bare).AbsoluteUri, clone);
                Assert.Equal("true", GitIn(clone, "config", "--get", "remote.origin.promisor"));
                var row = BranchIn(clone);
                GitIn(clone, "config", "core.repositoryformatversion", "1");
                GitIn(clone, "config", "extensions.partialClone", "origin");
                return row;
            }
            case "borrowed objects":
            {
                var clone = Path.Combine(Host.Scratch, "shared");
                GitIn(Host.Scratch, "clone", "-q", "--shared", TestDir, clone);
                return BranchIn(clone);
            }
            case "sparse checkout":
            {
                var tree = Worktree("topic");
                GitIn(tree, "sparse-checkout", "set", "--no-cone", "/topic.txt");
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            case "split index":
            {
                var tree = Worktree("topic");
                Git("config", "core.splitIndex", "true");
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            case "replace refs":
                Git("replace", Branch("topic"), Git("rev-parse", "main"));
                return (TestDir, ["archive", "branch", "topic"], null);
            case "gitlink in the index":
            {
                var tree = Worktree("topic");
                GitIn(tree, "update-index", "--add", "--cacheinfo", $"160000,{Git("rev-parse", "main")},vendored");
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            case "gitlink in history":
                Git("switch", "-q", "-c", "topic");
                Git("update-index", "--add", "--cacheinfo", $"160000,{Git("rev-parse", "main")},vendored");
                Git("commit", "-q", "-m", "vendor a repository");
                Git("switch", "-q", "main");
                return (TestDir, ["archive", "branch", "topic"], null);
            case "LFS pointer in history":
                Git("switch", "-q", "-c", "topic");
                Commit("asset.bin", LfsPointer, "an LFS asset");
                Git("switch", "-q", "main");
                return (TestDir, ["archive", "branch", "topic"], null);
            case "initialized nested repository":
            {
                var tree = Worktree("topic");
                GitIn(tree, "init", "-q", "nested");
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            case "special file":
            {
                var tree = Worktree("topic");
                NativeFiles.Fifo(Path.Combine(tree, "pipe"));
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            case "hard link":
            {
                var tree = Worktree("topic");
                NativeFiles.HardLink(Path.Combine(tree, "topic.txt"), Path.Combine(tree, "second-name.txt"));
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            case "extended attribute":
            {
                var tree = Worktree("topic");
                NativeFiles.Attribute(Path.Combine(tree, "topic.txt"));
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            case "reserve the volume cannot keep":
                File.WriteAllText(Path.Combine(TestDir, "dydo.json"), """{ "archive": { "reserveBytes": 9000000000000000000 } }""");
                Branch("topic");
                return (TestDir, ["archive", "branch", "topic"], null);
            case "negative reserve percent":
                File.WriteAllText(Path.Combine(TestDir, "dydo.json"), """{ "archive": { "reservePercent": -1 } }""");
                Branch("topic");
                return (TestDir, ["archive", "branch", "topic"], null);
            case "negative reserve bytes":
                File.WriteAllText(Path.Combine(TestDir, "dydo.json"), """{ "archive": { "reserveBytes": -5 } }""");
                Branch("topic");
                return (TestDir, ["archive", "branch", "topic"], null);
            case "bare repository inside the worktree":
            {
                var tree = Worktree("topic");
                GitIn(tree, "init", "-q", "--bare", "vendored.git");
                return (TestDir, ["archive", "worktree", tree], tree);
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(state), state, null);
        }
    }

    private (string, string[], string?) Conflicted(string operation, string rival)
    {
        Git("switch", "-q", "-c", rival);
        Commit("topic.txt", "rival's version\n", "rival");
        Git("switch", "-q", "main");
        var tree = Worktree("topic");
        var result = GitRunner.Run(tree, operation, rival);
        Assert.False(result.Ok, $"git {operation} {rival} did not stop on its conflict");
        return (TestDir, ["archive", "worktree", tree], tree);
    }

    private static (string, string[], string?) BranchIn(string clone)
    {
        GitIn(clone, "remote", "remove", "origin");
        GitIn(clone, "switch", "-q", "-c", "topic");
        CommitIn(clone, "topic.txt", "work on topic\n", "work on topic");
        GitIn(clone, "switch", "-q", "-");
        return (clone, ["archive", "branch", "topic"], null);
    }
}
