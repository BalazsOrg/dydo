namespace DynaDocs.Tests.Machine.Clean;

using DynaDocs.Services;
using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class FormerCleanTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("spec N10, an entry dydo clean archived before the fold is listed and restored by dydo archive, and stays as it was")]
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
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("an entry of the former clean that added a tracked path or holds an empty patch was refused, and one written under diff.noprefix was refused or restored into another file; each comes back whole")]
    [InlineData("new file staged")]
    [InlineData("new file intended to add")]
    [InlineData("file moved with git mv")]
    [InlineData("file untracked with git rm --cached")]
    [InlineData("staged and put back, so the patch is empty")]
    [InlineData("diff.noprefix, beside a listed file of the same name one folder up")]
    [InlineData("diff.noprefix, a file moved with git mv and edited")]
    [Trait("Job", "trap: DYD-3807 blocker 5 and DYD-3833, an entry of the former clean that added a tracked path or holds an empty patch was refused, and one written under diff.noprefix was refused or restored into another file; each comes back whole")]
    public void AnEntryOfTheFormerClean_ComesBackWhateverItHeld(string work)
    {
        const string source = "one\ntwo\nthree\nfour\nfive\n";
        Write(_case.Main, "src/code.txt", source);
        Write(_case.Main, "code.txt", source);
        Commit(_case.Main, "sources");
        var tree = Path.Combine(_case.Root, "back");
        var before = "";
        var entry = FormerEntry(tree, "feature", links: false, work: folder =>
        {
            switch (work)
            {
                case "new file staged":
                    Write(folder, "added.txt", "new\n");
                    Git(folder, "add", "added.txt");
                    break;
                case "new file intended to add":
                    Write(folder, "added.txt", "new\n");
                    Git(folder, "add", "-N", "added.txt");
                    break;
                case "file moved with git mv":
                    Git(folder, "mv", "src/code.txt", "src/moved.txt");
                    break;
                case "file untracked with git rm --cached":
                    Git(folder, "rm", "-q", "--cached", "src/code.txt");
                    break;
                case "staged and put back, so the patch is empty":
                    Write(folder, "readme.md", "staged\n");
                    Git(folder, "add", "readme.md");
                    Write(folder, "readme.md", "hello\n");
                    break;
                case "diff.noprefix, a file moved with git mv and edited":
                    Git(_case.Main, "config", "diff.noprefix", "true");
                    Git(folder, "mv", "src/code.txt", "src/moved.txt");
                    Write(folder, "src/moved.txt", source + "six\n");
                    break;
                default:
                    Git(_case.Main, "config", "diff.noprefix", "true");
                    Write(folder, "code.txt", "staged\n");
                    Git(folder, "add", "code.txt");
                    Write(folder, "code.txt", source);
                    Write(folder, "src/code.txt", "edited\n");
                    break;
            }
            before = Files(folder);
        });

        var (code, output) = DydoCli.RunCombined("archive", "restore", Path.GetFileName(entry));

        Assert.True(code == 0, output);
        File.Delete(Path.Combine(tree, "notes", "todo.txt"));
        File.Delete(Path.Combine(tree, "dydo", "agents", "Ada", "state.md"));
        Assert.Equal(before, Files(tree));
        Assert.Equal("", Git(tree, "diff", "--name-only").Text);
        var lost = work switch
        {
            "staged and put back, so the patch is empty" => "readme.md",
            "diff.noprefix, beside a listed file of the same name one folder up" => "code.txt",
            _ => null,
        };
        Assert.Equal(lost != null, output.Contains("NOT RESTORED", StringComparison.Ordinal));
        Assert.Contains("this entry is the former dydo clean's", output);
        if (lost != null)
            Assert.Contains($"NOT RESTORED {lost}:", output);
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-worktrees.md dydo archive restore, a refused restore of uncommitted work changes no branch, folder or registration and keeps the entry")]
    [InlineData("branch moved on")]
    [InlineData("branch checked out elsewhere")]
    [InlineData("path taken")]
    [InlineData("commit gone")]
    [InlineData("file missing")]
    [InlineData("patch damaged")]
    [InlineData("patch changes a file the entry does not list")]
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
                File.WriteAllText(Path.Combine(entry, "tracked.patch"), File.ReadAllText(Path.Combine(entry, "tracked.patch")).Replace(" hello", " hallo", StringComparison.Ordinal));
                break;
        }
        if (why == "patch changes a file the entry does not list")
            File.AppendAllText(Path.Combine(entry, "tracked.patch"), "diff --git a/extra.txt b/extra.txt\nnew file mode 100644\n--- /dev/null\n+++ b/extra.txt\n@@ -0,0 +1 @@\n+extra\n");
        var before = (Git(_case.Main, "for-each-ref").Text, Git(_case.Main, "worktree", "list", "--porcelain").Text, Files(_case.Root));

        string[] option = why == "--remote" ? ["--remote"] : [];
        var (code, output) = why == "rebuild stopped"
            ? StoppedRestore(Path.GetFileName(entry))
            : DydoCli.RunCombined(["archive", "restore", Path.GetFileName(entry), .. option]);

        Assert.True(code == 2, output);
        Assert.Contains(entry, output);
        Assert.DoesNotContain("deletion progress", output);
        Assert.Equal(before, (Git(_case.Main, "for-each-ref").Text, Git(_case.Main, "worktree", "list", "--porcelain").Text, Files(_case.Root)));
        Assert.Equal(why == "path taken", Directory.Exists(tree));
        if (why is "branch moved on" or "rebuild stopped")
        {
            var (again, text) = DydoCli.RunCombined("archive", "restore", Path.GetFileName(entry), "--branch", "renamed");
            Assert.True(again == 0, text);
        }
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("the old name dydo clean still does its job, with the same arguments, stdout and exit codes, and says on stderr that it is dydo archive clean now")]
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
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("spec N10 one archive, one cleanup: any real archive run expires both kinds of entry, each past its own period, the former clean's included")]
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
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a former entry whose branch was deleted lost its commit to git gc before its 90 days; any real run now keeps the commit, and list and restore work whatever the size cap says")]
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
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, an expired entry takes the ref that kept its commit")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, an expired entry takes the ref that kept its commit")]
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

    private string FormerEntry(string tree, string? branch, bool links, string? head = null, Action<string>? work = null)
    {
        if (branch == null)
            Git(_case.Main, "worktree", "add", "-q", "--detach", tree);
        else
            _case.AddWorktree(branch, tree);
        work ??= folder => Write(folder, "readme.md", "hello\nchanged\n");
        work(tree);
        Write(tree, "notes/todo.txt", "draft\n");
        Write(tree, "dydo/agents/Ada/state.md", "evidence\n");
        var entry = Path.Combine(_case.FormerRoot, DateTime.UtcNow.AddDays(-5).ToString("yyyyMMdd'T'HHmmss'Z'", System.Globalization.CultureInfo.InvariantCulture) + "-" + (branch ?? "detached-abc1234"));
        Directory.CreateDirectory(entry);
        var tracked = Git(tree, "status", "--porcelain=v1", "-z", "--no-renames", "--untracked-files=no").Entries.Select(line => line[3..]).ToList();
        if (tracked.Count > 0)
            File.WriteAllBytes(Path.Combine(entry, "tracked.patch"), Git(tree, "diff", "HEAD", "--binary").Output);
        var files = tracked.Select(path => (Path: path, Kind: "tracked"))
            .Concat(Git(tree, "ls-files", "--others", "--exclude-standard", "-z").Entries.Select(path => (Path: path, Kind: "untracked")))
            .Append((Path: "dydo/agents/Ada/state.md", Kind: "evidence")).ToList();
        foreach (var (path, kind) in files.Where(file => file.Kind != "tracked"))
            WriteBytes(entry, $"{kind}/{path}", File.ReadAllBytes(Path.Combine(tree, path)));
        var manifest = new System.Text.Json.Nodes.JsonObject
        {
            ["worktree"] = tree,
            ["branch"] = branch,
            ["head"] = head ?? Git(tree, "rev-parse", "HEAD").Text.Trim(),
            ["archivedUtc"] = "2026-12-01T10:00:00.0000000Z",
            ["files"] = new System.Text.Json.Nodes.JsonArray([.. files.Select(file => new System.Text.Json.Nodes.JsonObject
            {
                ["path"] = file.Path,
                ["kind"] = file.Kind,
                ["bytes"] = File.Exists(Path.Combine(tree, file.Path)) ? new FileInfo(Path.Combine(tree, file.Path)).Length : 0,
            })]),
        };
        if (links)
            manifest["links"] = System.Text.Json.Nodes.JsonNode.Parse("""[ { "path": "link", "linksTo": "file", "target": "/nowhere" } ]""");
        Write(entry, "manifest.json", manifest.ToJsonString());
        Git(_case.Main, "worktree", "remove", "--force", tree);
        if (branch != null)
            Git(_case.Main, "branch", "-q", "-D", branch);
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

    private static string Files(string folder) => string.Join("\n", Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
        .Select(file => Path.GetRelativePath(folder, file)).Where(file => !file.Contains("/.git/", StringComparison.Ordinal) && !file.StartsWith("origin.git", StringComparison.Ordinal))
        .Order(StringComparer.Ordinal).Select(file => $"{file} {Convert.ToBase64String(File.ReadAllBytes(Path.Combine(folder, file)))}"));
}
