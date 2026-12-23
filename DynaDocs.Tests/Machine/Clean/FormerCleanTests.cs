namespace DynaDocs.Tests.Machine.Clean;

using DynaDocs.Services;
using static CleanCase;

/// <summary>
/// What a user of the former <c>dydo clean</c> keeps: the old command name, and every entry it archived, listed,
/// restored and expired by the one archive (DYD-1261; spec N10; dydo-commands-worktrees.md, dydo clean).
/// </summary>
[Collection("Integration")]
public sealed class FormerCleanTests : IDisposable
{
    // The bytes the last dydo clean wrote for this tree: git diff HEAD --binary, and a manifest without hashes.
    private const string Patch = "diff --git a/readme.md b/readme.md\n--- a/readme.md\n+++ b/readme.md\n@@ -1 +1,2 @@\n hello\n+changed\n";

    private const string Links = ", \"links\": [ { \"path\": \"link\", \"linksTo\": \"file\", \"target\": \"/nowhere\" } ]";

    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [InlineData("branch still at its commit", "feature")]
    [InlineData("branch deleted", "feature")]
    [InlineData("no links recorded", "feature")]
    [InlineData("detached", null)]
    [Trait("Job", "contract: spec N10, DYD-1261 an entry dydo clean archived before the fold is listed and restored by dydo archive, and stays as it was")]
    public void AnEntryOfTheFormerClean_IsListedAndRestored(string state, string? branch)
    {
        var tree = Path.Combine(_case.Root, "back");
        var entry = FormerEntry(tree, branch, links: state != "no links recorded");
        if (state == "branch still at its commit")
            Git(_case.Main, "branch", "feature");
        var id = Path.GetFileName(entry);
        var before = Files(entry);

        var list = DydoCli.Run("archive", "list");
        var (code, output) = DydoCli.RunCombined("archive", "restore", id);

        Assert.Equal(0, list.Code);
        Assert.Contains(id, list.Stdout);
        Assert.True(code == 0, output);
        Assert.Equal("hello\nchanged\n", File.ReadAllText(Path.Combine(tree, "readme.md")));
        Assert.Equal("draft\n", File.ReadAllText(Path.Combine(tree, "notes", "todo.txt")));
        Assert.Equal("evidence\n", File.ReadAllText(Path.Combine(tree, "dydo", "agents", "Ada", "state.md")));
        if (state != "no links recorded")
            Assert.Equal("/nowhere", new FileInfo(Path.Combine(tree, "link")).LinkTarget);
        var attached = GitRunner.Run(tree, "symbolic-ref", "-q", "--short", "HEAD");
        Assert.Equal(branch ?? "", attached.Text.Trim());
        Assert.Equal(before, Files(entry));
    }

    [Theory]
    [InlineData("branch moved on")]
    [InlineData("branch checked out elsewhere")]
    [InlineData("path taken")]
    [InlineData("commit gone")]
    [InlineData("file missing")]
    [InlineData("patch damaged")]
    [InlineData("--remote")]
    [InlineData("rebuild stopped")]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive restore, a refused restore of uncommitted work changes no branch, folder or registration and keeps the entry")]
    public void ARefusedRestore_LeavesNothingBehind(string why)
    {
        var tree = Path.Combine(_case.Root, "deep", "back");
        var entry = FormerEntry(tree, "feature", links: false, head: why == "commit gone" ? new string('a', 40) : null);
        switch (why)
        {
            case "branch moved on":
                var moved = Git(_case.Main, "commit-tree", "-p", "HEAD", "-m", "newer", "HEAD^{tree}").Text.Trim();
                Git(_case.Main, "branch", "feature", moved);
                break;
            case "branch checked out elsewhere":
                _case.AddWorktree("feature");
                break;
            case "path taken":
                Write(tree, "mine.txt", "mine\n");
                break;
            case "file missing":
                File.Delete(Path.Combine(entry, "untracked", "notes", "todo.txt"));
                break;
            case "patch damaged":
                File.WriteAllText(Path.Combine(entry, "tracked.patch"), Patch.Replace(" hello", " hallo", StringComparison.Ordinal));
                break;
        }
        var before = (Git(_case.Main, "for-each-ref").Text, Git(_case.Main, "worktree", "list", "--porcelain").Text, Files(_case.Root));

        string[] option = why == "--remote" ? ["--remote"] : [];
        var (code, output) = why == "rebuild stopped"
            ? StoppedRestore(Path.GetFileName(entry))
            : DydoCli.RunCombined(["archive", "restore", Path.GetFileName(entry), .. option]);

        Assert.True(code == 2, output);
        Assert.Equal(before, (Git(_case.Main, "for-each-ref").Text, Git(_case.Main, "worktree", "list", "--porcelain").Text, Files(_case.Root)));
        Assert.Equal(why == "path taken", Directory.Exists(tree));
        if (why is "branch moved on" or "rebuild stopped")
        {
            var (again, text) = DydoCli.RunCombined("archive", "restore", Path.GetFileName(entry), "--branch", "renamed");
            Assert.True(again == 0, text);
        }
    }

    [Fact]
    [Trait("Job", "contract: DYD-1261 the old name dydo clean still does its job, with the same arguments, stdout and exit codes, and says on stderr that it is dydo archive clean now")]
    public void TheOldName_StillWorks_AndSaysWhereItWent()
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, "notes.txt", "draft\n");

        var usage = DydoCli.Run("clean");
        var dry = DydoCli.Run("clean", "--dry-run", "feature");
        var real = DydoCli.Run("clean", "feature");
        var list = DydoCli.Run("clean", "--archive");

        Assert.Equal((2, 0, 0, 0), (usage.Code, dry.Code, real.Code, list.Code));
        Assert.StartsWith($"would archive and remove {tree} -> ", LineFor(dry.Stdout, tree));
        Assert.StartsWith($"archived and removed {tree} -> ", LineFor(real.Stdout, tree));
        Assert.Contains(Path.GetFileName(Assert.Single(_case.ArchiveEntries())), list.Stdout);
        Assert.All(new[] { usage, dry, real }, run => Assert.StartsWith("dydo clean is now dydo archive clean; ", run.Stderr));
        Assert.StartsWith("dydo clean --archive is now dydo archive list; ", list.Stderr);
        Assert.DoesNotContain("is now", dry.Stdout + real.Stdout + list.Stdout);
    }

    [Theory]
    [InlineData("branch")]
    [InlineData("worktree")]
    [InlineData("clean")]
    [Trait("Job", "contract: spec N10 one archive, one cleanup: any real archive run expires both kinds of entry, each past its own period, the former clean's included")]
    public void OneCleanup_RunsWhicheverSubcommandRan(string subcommand)
    {
        var expired = new[] { true, false }.Select(former => _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-91), "old", 10, former)).ToList();
        var kept = new[] { true, false }.Select(former => _case.MakeArchiveEntry(DateTime.UtcNow.AddDays(-31), "young", 10, former)).ToList();
        Git(_case.Main, "remote", "remove", "origin");
        var tree = _case.AddWorktree("feature");
        if (subcommand == "branch")
            Git(_case.Main, "branch", "spare");

        var (code, output) = DydoCli.RunCombined("archive", subcommand, subcommand == "branch" ? "spare" : tree);

        Assert.True(code == 0, output);
        Assert.All(expired, entry => Assert.False(Directory.Exists(entry), $"{entry} outlived its 90 days"));
        Assert.All(kept, entry => Assert.True(Directory.Exists(entry), $"{entry} went before its 90 days"));
    }

    [Fact]
    [Trait("Job", "trap: DYD-1261 a former entry whose branch was deleted lost its commit to git gc before its 90 days; any real run now keeps the commit, and list and restore work whatever the size cap says")]
    public void AFormerEntrysCommit_SurvivesGarbageCollection_AfterAnyRealRun()
    {
        var loose = Path.Combine(_case.Root, "loose");
        Git(_case.Main, "worktree", "add", "-q", "--detach", loose);
        CommitFile(loose, "only.txt", "only here\n");
        var head = Git(loose, "rev-parse", "HEAD").Text.Trim();
        var tree = Path.Combine(_case.Root, "back");
        var entry = FormerEntry(tree, "feature", links: false, head: head);
        Git(_case.Main, "worktree", "remove", "--force", loose);

        Assert.Equal(0, _case.Clean("--all").Code);
        Git(_case.Main, "reflog", "expire", "--expire=now", "--all");
        Git(_case.Main, "gc", "-q", "--prune=now");
        File.WriteAllText(Path.Combine(_case.Main, "dydo.json"), """{ "clean": { "archiveSizeCapMb": 0 } }""");
        var list = DydoCli.Run("archive", "list");
        var (code, output) = DydoCli.RunCombined("archive", "restore", Path.GetFileName(entry));

        Assert.True(list.Code == 0 && code == 0, list.Stderr + output);
        Assert.Equal("only here\n", File.ReadAllText(Path.Combine(tree, "only.txt")));
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-worktrees.md dydo archive clean, an expired entry takes the ref that kept its commit")]
    public void AnExpiredEntry_TakesItsRefWithIt()
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, "notes.txt", "draft\n");
        Assert.Equal(0, _case.Clean("feature").Code);
        Assert.NotEqual("", Git(_case.Main, "for-each-ref", "refs/dydo-archive").Text);
        var later = new SafeDeleteDependencies { Now = () => DateTimeOffset.UtcNow.AddDays(91) };

        var (code, _, _) = ConsoleCapture.All(() => DynaDocs.Commands.CliParsing.Parse(
            DynaDocs.Commands.ArchiveCommand.Create(_case.Main, later, Console.Out), ["clean", "--all"]).Invoke());

        Assert.Equal(0, code);
        Assert.Empty(_case.ArchiveEntries());
        Assert.Equal("", Git(_case.Main, "for-each-ref", "refs/dydo-archive").Text);
    }

    private string FormerEntry(string tree, string? branch, bool links, string? head = null)
    {
        var entry = Path.Combine(_case.FormerRoot, DateTime.UtcNow.AddDays(-5).ToString("yyyyMMdd'T'HHmmss'Z'", System.Globalization.CultureInfo.InvariantCulture) + "-" + (branch ?? "detached-abc1234"));
        Write(entry, "tracked.patch", Patch);
        Write(entry, "untracked/notes/todo.txt", "draft\n");
        Write(entry, "evidence/dydo/agents/Ada/state.md", "evidence\n");
        Write(entry, "manifest.json", $$"""
            {
              "worktree": "{{tree}}",
              "branch": {{System.Text.Json.JsonSerializer.Serialize(branch)}},
              "head": "{{head ?? _case.Tip("HEAD")}}",
              "archivedUtc": "2026-12-01T10:00:00.0000000Z",
              "files": [
                { "path": "readme.md", "kind": "tracked", "bytes": 14 },
                { "path": "notes/todo.txt", "kind": "untracked", "bytes": 6 },
                { "path": "dydo/agents/Ada/state.md", "kind": "evidence", "bytes": 9 }
              ]{{(links ? Links : "")}}
            }
            """);
        return entry;
    }

    private (int Code, string Output) StoppedRestore(string id)
    {
        var dependencies = new SafeDeleteDependencies
        {
            Checkpoint = name => { if (name == "before-reconstruct") throw new IOException("No space left on device"); },
        };
        var (code, stdout, stderr) = ConsoleCapture.All(() => DynaDocs.Commands.CliParsing.Parse(
            DynaDocs.Commands.ArchiveCommand.Create(_case.Main, dependencies, Console.Out), ["restore", id]).Invoke());
        return (code, stdout + stderr);
    }

    // Everything outside git's own bookkeeping, the archive's folders included.
    private static string Files(string folder) => string.Join("\n", Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
        .Select(file => Path.GetRelativePath(folder, file)).Where(file => !file.Contains("/.git/", StringComparison.Ordinal) && !file.StartsWith("origin.git", StringComparison.Ordinal))
        .Order(StringComparer.Ordinal).Select(file => $"{file} {new FileInfo(Path.Combine(folder, file)).Length}"));
}
