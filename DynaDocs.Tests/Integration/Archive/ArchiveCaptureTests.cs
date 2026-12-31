namespace DynaDocs.Tests.Integration.Archive;

using System.Text.RegularExpressions;
using DynaDocs.Services;
using Dytest.TestTags;

[Collection("Integration")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ArchiveCaptureTests : ArchiveCaseBase
{
    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (every file, empty folders, link and mode metadata, the index; partially staged and working versions distinct; no commit; links not traversed)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (every file, empty folders, link and mode metadata, the index; partially staged and working versions distinct; no commit; links not traversed)")]
    public async Task EveryKindOfWork_ComesBackAfterTheSourceForgetsIt()
    {
        Commit(".gitignore", "*.bin\n", "ignore binaries");
        Commit("script.sh", "echo hi\n", "script");
        Commit("doomed.txt", "to be deleted\n", "doomed");
        var tree = Worktree("topic");
        var outside = Path.Combine(Host.Scratch, "outside.txt");
        File.WriteAllText(outside, "outside the tree\n");
        File.WriteAllText(Path.Combine(tree, "topic.txt"), "work on topic\nunstaged edit\n");
        File.WriteAllText(Path.Combine(tree, "staged.txt"), "staged only\n");
        GitIn(tree, "add", "staged.txt");
        File.WriteAllText(Path.Combine(tree, "partial.txt"), "index version\n");
        GitIn(tree, "add", "partial.txt");
        File.WriteAllText(Path.Combine(tree, "partial.txt"), "working version\n");
        File.WriteAllText(Path.Combine(tree, "untracked.txt"), "never added\n");
        File.WriteAllText(Path.Combine(tree, "intent.txt"), "added with intent only\n");
        GitIn(tree, "add", "--intent-to-add", "intent.txt");
        File.WriteAllBytes(Path.Combine(tree, "ignored.bin"), [0, 1, 2, 255, 13, 10]);
        Directory.CreateDirectory(Path.Combine(tree, "empty", "nested"));
        File.SetUnixFileMode(Path.Combine(tree, "script.sh"), (UnixFileMode)0b111_101_101);
        File.CreateSymbolicLink(Path.Combine(tree, "outside-link"), "../../outside.txt");
        File.Delete(Path.Combine(tree, "doomed.txt"));
        var before = TreeState.Of(tree);
        var commits = Git("rev-list", "--all");

        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        Assert.False(Directory.Exists(tree));
        CollectGarbage();
        var restore = await DydoAsync("archive", "restore", ArchiveIds().Single());

        restore.AssertSuccess();
        Assert.Equal(before, TreeState.Of(tree));
        Assert.Equal("outside the tree\n", File.ReadAllText(outside));
        Assert.Equal("../../outside.txt", new FileInfo(Path.Combine(tree, "outside-link")).LinkTarget);
        Assert.Empty(GitIn(tree, "rev-list", "--all").Split('\n').Except(commits.Split('\n')));
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Trap("the old ResolvedStashConflict journey (a resolved conflict's stages survive as resolve-undo, so checkout -m recreates it after the source forgets them)")]
    [Trait("Job", "trap: the old ResolvedStashConflict journey (a resolved conflict's stages survive as resolve-undo, so checkout -m recreates it after the source forgets them)")]
    public async Task ResolvedStashConflict_CanBeRecreatedAfterTheRoundTrip()
    {
        Commit("shared.txt", "base\n", "base");
        var tree = Worktree("topic");
        File.WriteAllText(Path.Combine(tree, "shared.txt"), "stashed version\n");
        GitIn(tree, "stash", "-q");
        CommitIn(tree, "shared.txt", "committed version\n", "rival edit");
        Assert.False(GitRunner.Run(tree, "stash", "apply", "-q").Ok, "the stash applied without a conflict");
        var stashed = GitIn(tree, "rev-parse", ":3:shared.txt");
        File.WriteAllText(Path.Combine(tree, "shared.txt"), "resolved by hand\n");
        GitIn(tree, "add", "shared.txt");
        GitIn(tree, "stash", "drop", "-q");
        var before = TreeState.Of(tree);

        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        CollectGarbage();
        Assert.False(GitRunner.Run(TestDir, "cat-file", "-e", stashed).Ok, "the stashed version outlived the stash and the garbage collection");
        (await DydoAsync("archive", "restore", ArchiveIds().Single())).AssertSuccess();

        Assert.Equal(before, TreeState.Of(tree));
        GitIn(tree, "checkout", "-m", "--", "shared.txt");
        var recreated = File.ReadAllText(Path.Combine(tree, "shared.txt"));
        Assert.Contains("stashed version", recreated);
        Assert.Contains("committed version", recreated);
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (twin of the nested-repository refusal: repository-like files that are no repository are ordinary files)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (twin of the nested-repository refusal: repository-like files that are no repository are ordinary files)")]
    public async Task RepositoryLookalikeFolder_ComesBackAsOrdinaryFiles()
    {
        var tree = Worktree("topic");
        var lookalike = Path.Combine(tree, "notes");
        Directory.CreateDirectory(Path.Combine(lookalike, "refs"));
        File.WriteAllText(Path.Combine(lookalike, "HEAD"), "not a ref\n");
        File.WriteAllText(Path.Combine(lookalike, "refs", "readme.txt"), "just a folder called refs\n");
        var before = TreeState.Of(tree);

        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        CollectGarbage();
        (await DydoAsync("archive", "restore", ArchiveIds().Single())).AssertSuccess();

        Assert.Equal(before, TreeState.Of(tree));
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (a versioned manifest, a nonempty self-contained history bundle, every tip, payload hashes)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (a versioned manifest, a nonempty self-contained history bundle, every tip, payload hashes)")]
    public async Task Entry_HoldsAVersionedManifestAndASelfContainedBundle()
    {
        var tip = Branch("topic");

        (await DydoAsync("archive", "branch", "topic")).AssertSuccess();

        var entry = Path.Combine(ArchiveRoot, ArchiveIds().Single());
        var files = Directory.EnumerateFiles(entry, "*", SearchOption.AllDirectories).ToList();
        var manifest = files.Select(File.ReadAllText).Where(text => text.TrimStart().StartsWith('{'))
            .FirstOrDefault(text => Regex.IsMatch(text, @"""version""\s*:\s*\d", RegexOptions.IgnoreCase));
        Assert.True(manifest != null, "no versioned JSON manifest in the entry");
        foreach (var payload in files.Where(f => File.ReadAllText(f) != manifest))
        {
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(payload)));
            Assert.True(manifest.Contains(hash, StringComparison.OrdinalIgnoreCase), $"the manifest holds no hash of {Path.GetFileName(payload)}");
        }
        var empty = Path.Combine(Host.Scratch, "empty-repository");
        GitIn(Host.Scratch, "init", "-q", empty);
        var bundles = files.Where(f => new FileInfo(f).Length > 0 && GitRunner.Run(empty, "bundle", "verify", "-q", f).Ok).ToList();
        Assert.True(bundles.Count > 0, "no bundle in the entry verifies in an empty repository");
        Assert.Contains(bundles, bundle => GitIn(empty, "bundle", "list-heads", bundle).Contains(tip, StringComparison.Ordinal));
    }

    [SkippableTheory]
    [Feature("dydo.archive"), EndToEndTest, Trap("repository-local exclude and attribute inputs survive the proof and the restore")]
    [Trait("Job", "trap: DYD-1133 (repository-local exclude and attribute inputs survive the proof and the restore)")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task RepositoryExcludeAndAttributes_KeepTheirMeaningAfterTheRoundTrip(bool exclude, bool attributes)
    {
        var info = Path.Combine(TestDir, ".git", "info");
        Directory.CreateDirectory(info);
        if (exclude) File.WriteAllBytes(Path.Combine(info, "exclude"), "# local rules\r\nlocal-only.log\r\n"u8.ToArray());
        if (attributes) File.WriteAllText(Path.Combine(info, "attributes"), "*.txt text eol=lf archive-proof=local\n");
        var tree = Worktree("topic");
        File.WriteAllText(Path.Combine(tree, "local-only.log"), "private ignored bytes\n");
        File.WriteAllText(Path.Combine(tree, "file.txt"), "base\r\n");
        if (attributes) GitIn(tree, "add", "file.txt");
        else File.WriteAllText(Path.Combine(tree, "file.txt"), "base\n");
        File.WriteAllText(Path.Combine(tree, "unique.txt"), "unique staged bytes\n");
        GitIn(tree, "add", "unique.txt");
        var inputs = InfoFiles(info);
        var before = TreeState.Of(tree);
        var staged = GitIn(tree, "rev-parse", ":unique.txt");

        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        CollectGarbage();
        Assert.False(GitRunner.Run(TestDir, "cat-file", "-e", staged).Ok, "the staged blob outlived the source's garbage collection");
        (await DydoAsync("archive", "restore", ArchiveIds().Single())).AssertSuccess();

        Assert.Equal(before, TreeState.Of(tree));
        Assert.Equal(inputs, InfoFiles(info));
        Assert.Equal(attributes ? "file.txt: archive-proof: local" : "file.txt: archive-proof: unspecified", GitIn(tree, "check-attr", "archive-proof", "--", "file.txt"));
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Trap("a Linux filename holding colons round-trips by its exact name and bytes")]
    [Trait("Job", "trap: DYD-1134 (a Linux filename holding colons round-trips by its exact name and bytes)")]
    public async Task IgnoredFileWithColonsInItsName_ComesBackByItsExactName()
    {
        Commit(".gitignore", "ignored/\n", "ignore");
        var tree = Worktree("topic");
        const string relative = "ignored/logs/run-2026-11-16T21:25:15.log";
        byte[] bytes = [0, 255, 13, 10, 58, 128, 0];
        Directory.CreateDirectory(Path.Combine(tree, "ignored", "logs"));
        File.WriteAllBytes(Path.Combine(tree, relative), bytes);

        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        CollectGarbage();
        (await DydoAsync("archive", "restore", ArchiveIds().Single())).AssertSuccess();

        Assert.Equal(["run-2026-11-16T21:25:15.log"], Directory.GetFiles(Path.Combine(tree, "ignored", "logs")).Select(Path.GetFileName));
        Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(tree, relative)));
        Assert.Contains("!! " + relative, GitIn(tree, "status", "--porcelain=v1", "--ignored", "--untracked-files=all"));
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (saved file-mode settings reach the restored config.worktree; shared settings unchanged)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (saved file-mode settings reach the restored config.worktree; shared settings unchanged)")]
    public async Task WorktreeOnlySettings_ReachTheRestoredWorktree_AndSharedSettingsStay()
    {
        Git("config", "extensions.worktreeConfig", "true");
        Commit("script.sh", "echo hi\n", "script");
        var tree = Worktree("topic");
        GitIn(tree, "config", "--worktree", "core.filemode", "false");
        File.SetUnixFileMode(Path.Combine(tree, "script.sh"), (UnixFileMode)0b111_101_101);
        var shared = File.ReadAllBytes(Path.Combine(TestDir, ".git", "config"));
        var status = GitIn(tree, "status", "--porcelain=v1", "--ignored", "--untracked-files=all");

        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        CollectGarbage();
        (await DydoAsync("archive", "restore", ArchiveIds().Single())).AssertSuccess();

        Assert.Equal("false", GitIn(tree, "config", "--worktree", "--get", "core.filemode"));
        Assert.Equal(status, GitIn(tree, "status", "--porcelain=v1", "--ignored", "--untracked-files=all"));
        Assert.Equal(shared, File.ReadAllBytes(Path.Combine(TestDir, ".git", "config")));
    }

    [SkippableFact]
    [Feature("dydo.archive"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive (with worktree config off, restore refuses when inherited settings differ, and changes no shared setting); trap: (the refused restore left its branch and worktree, so the retry collided)")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive (with worktree config off, restore refuses when inherited settings differ, and changes no shared setting); trap: DYD-3407 (the refused restore left its branch and worktree, so the retry collided)")]
    public async Task ChangedSharedSettings_RefuseTheRestore_LeaveNothingBehind_AndTheRetrySucceeds()
    {
        var tree = Worktree("topic");
        (await DydoAsync("archive", "worktree", tree)).AssertSuccess();
        Git("config", "core.autocrlf", "true");
        var shared = File.ReadAllBytes(Path.Combine(TestDir, ".git", "config"));
        var id = ArchiveIds().Single();
        var before = State();

        var restore = await DydoAsync("archive", "restore", id);

        restore.AssertExitCode(2);
        Assert.Contains("core.autocrlf", restore.Stdout);
        Assert.Equal(shared, File.ReadAllBytes(Path.Combine(TestDir, ".git", "config")));
        Assert.Equal(before, State());
        Assert.False(Directory.Exists(tree), "the refused restore left a folder");

        Git("config", "--unset", "core.autocrlf");
        (await DydoAsync("archive", "restore", id)).AssertSuccess();
        Assert.True(File.Exists(Path.Combine(tree, "topic.txt")));
    }

    private static string[] InfoFiles(string info) => new[] { "exclude", "attributes" }.Select(name => Path.Combine(info, name))
        .Select(path => File.Exists(path) ? Convert.ToBase64String(File.ReadAllBytes(path)) : "absent").ToArray();
}
