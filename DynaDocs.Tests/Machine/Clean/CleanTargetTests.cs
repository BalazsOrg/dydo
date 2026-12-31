namespace DynaDocs.Tests.Machine.Clean;

using System.Diagnostics;
using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanTargetTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, naming no worktree, or naming one with --all, is a usage error with exit 2")]
    [InlineData]
    [InlineData("--all", "feature")]
    [InlineData("--dry-run")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, naming no worktree, or naming one with --all, is a usage error with exit 2")]
    public void NoTargetOrBothTargetForms_IsAUsageError(params string[] args)
    {
        var tree = _case.AddWorktree("feature");

        var (code, stdout, stderr) = _case.Clean(args);

        Assert.Equal(2, code);
        Assert.Equal("", stdout);
        Assert.Contains("dydo archive clean --dry-run <worktree>", stderr);
        Assert.True(Directory.Exists(tree));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, a worktree named by path or branch is removed and its line says removed and whether its branch was deleted")]
    [InlineData("path")]
    [InlineData("branch")]
    [InlineData("relative path")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, a worktree named by path or branch is removed and its line says removed and whether its branch was deleted")]
    public void ANamedWorktree_IsRemoved_WithOneLine(string form)
    {
        var tree = _case.AddWorktree("feature");
        CommitFile(tree, "feature.txt", "done\n");
        Git(tree, "push", "-q", "origin", "feature:master");
        var name = form switch { "path" => tree, "branch" => "feature", _ => Path.Combine(".claude", "worktrees", "feature") };

        var (code, stdout, _) = _case.Clean(name);

        Assert.Equal(0, code);
        Assert.False(Directory.Exists(tree));
        Assert.DoesNotContain(tree, Git(_case.Main, "worktree", "list").Text);
        Assert.StartsWith($"removed {tree}; branch feature deleted", LineFor(stdout, tree));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, a named worktree that is not one of this repository's is skipped with exit 2")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, a named worktree that is not one of this repository's is skipped with exit 2")]
    public void AnUnknownWorktree_IsSkipped_ExitTwo()
    {
        var tree = _case.AddWorktree("feature");

        var (code, stdout, _) = _case.Clean("no-such-tree");

        Assert.Equal(2, code);
        Assert.StartsWith("skipped no-such-tree:", stdout);
        Assert.True(Directory.Exists(tree));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, never touched: the main checkout, the current directory's worktree, a locked one, a busy one, one whose dydo.json cannot be parsed; each skipped with its reason and branch kept, exit 2 when named; trap: (locked trees, detached ones included)")]
    [InlineData("main checkout", "main checkout")]
    [InlineData("current directory", "current directory")]
    [InlineData("locked", "locked")]
    [InlineData("locked, detached", "locked")]
    [InlineData("busy", "running process")]
    [InlineData("dydo.json at HEAD", "dydo.json")]
    [InlineData("dydo.json in the tree", "dydo.json")]
    [InlineData("a null entry at HEAD", "dydo.json")]
    [InlineData("a null entry in the tree", "dydo.json")]
    [InlineData("not UTF-8 at HEAD", "dydo.json")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, never touched: the main checkout, the current directory's worktree, a locked one, a busy one, one whose dydo.json cannot be parsed; each skipped with its reason and branch kept, exit 2 when named; trap: DYD-362 (locked trees, detached ones included)")]
    public void AWorktreeItNeverTouches_IsSkippedWithItsReason_AndKeepsItsBranch(string kind, string reason)
    {
        var tree = kind switch
        {
            "main checkout" => _case.Main,
            "locked, detached" => Path.Combine(_case.Main, ".claude", "worktrees", "detached"),
            _ => _case.AddWorktree("feature"),
        };
        if (kind == "locked, detached")
        {
            Git(_case.Main, "worktree", "add", "-q", "--detach", tree);
            Git(_case.Main, "worktree", "lock", tree);
        }
        Write(tree, "notes.txt", "draft\n");
        Process? user = null;
        switch (kind)
        {
            case "main checkout":
                Environment.CurrentDirectory = _case.AddWorktree("elsewhere", Path.Combine(_case.Root, "elsewhere"));
                break;
            case "current directory":
                Environment.CurrentDirectory = Directory.CreateDirectory(Path.Combine(tree, "sub")).FullName;
                break;
            case "locked":
                Git(_case.Main, "worktree", "lock", tree);
                break;
            case "busy":
                if (!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows())
                    return;
                user = StartIn(Directory.CreateDirectory(Path.Combine(tree, "sub")).FullName);
                break;
            case "dydo.json at HEAD":
                Write(tree, "dydo.json", "{ not json");
                Commit(tree, "a broken config");
                Write(tree, "dydo.json", """{"structure":{"root":"dydo"}}""");
                break;
            case "dydo.json in the tree":
                Write(tree, "dydo.json", "{ not json");
                break;
            case "a null entry at HEAD":
                Write(tree, "dydo.json", """{"nudges":[null]}""");
                Commit(tree, "a null nudge");
                Write(tree, "dydo.json", """{"structure":{"root":"dydo"}}""");
                break;
            case "a null entry in the tree":
                Write(tree, "dydo.json", """{"scanExclude":[null]}""");
                break;
            case "not UTF-8 at HEAD":
                WriteBytes(tree, "dydo.json", [.. "{\"structure\":{\"root\":\"caf"u8, 0xE9, .. "\"}}"u8]);
                Commit(tree, "a root saved as Windows-1252");
                Write(tree, "dydo.json", """{"structure":{"root":"dydo"}}""");
                break;
        }

        try
        {
            var (code, stdout, _) = _case.Clean(tree);

            Assert.Equal(2, code);
            Assert.Equal("draft\n", File.ReadAllText(Path.Combine(tree, "notes.txt")));
            Assert.Empty(_case.ArchiveEntries());
            var line = LineFor(stdout, tree);
            Assert.StartsWith($"skipped {tree}: ", line);
            Assert.Contains(reason, line[..line.LastIndexOf("; ", StringComparison.Ordinal)][$"skipped {tree}: ".Length..]);
            var branch = kind switch { "main checkout" => "master", "locked, detached" => null, _ => "feature" };
            Assert.EndsWith(branch == null ? "; no branch (detached HEAD)" : $"branch {branch} kept (worktree not removed)", line);
            if (branch != null)
                Assert.True(_case.HasBranch(branch));
        }
        finally
        {
            Stop(user);
        }
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, a dry run skips a worktree whose dydo.json cannot be parsed, since which evidence it holds is unknown")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, a dry run skips a worktree whose dydo.json cannot be parsed, since which evidence it holds is unknown")]
    public void ADryRun_SkipsAWorktreeWhoseDydoJsonCannotBeParsed()
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, "dydo.json", "{ not json");

        var (code, stdout, _) = _case.Clean("--dry-run", tree);

        Assert.Equal(2, code);
        Assert.StartsWith($"skipped {tree}: ", LineFor(stdout, tree));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean --all removes every linked worktree it may remove and exits 0 past the ones it skips; trap: T3's worktrees are T3's, counted in one line however many there are, locked trees")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean --all removes every linked worktree it may remove and exits 0 past the ones it skips; trap: DYD-407 T3's worktrees are T3's, counted in one line however many there are, DYD-362 locked trees")]
    public void All_RemovesWhatItMay_SkipsTheRest_ExitZero()
    {
        var locked = _case.AddWorktree("locked");
        Git(_case.Main, "worktree", "lock", locked);
        var t3 = _case.AddWorktree("thread", Path.Combine(_case.T3Root, "thread"));
        _case.AddWorktree("thread-2", Path.Combine(_case.T3Root, "thread-2"));
        var plain = _case.AddWorktree("plain");
        var other = _case.AddWorktree("other");

        var (code, stdout, _) = _case.Clean("--all");

        Assert.Equal(0, code);
        Assert.True(Directory.Exists(_case.Main) && Directory.Exists(locked) && Directory.Exists(t3));
        Assert.False(Directory.Exists(plain) || Directory.Exists(other));
        Assert.Contains(stdout.Split('\n'), line => line.StartsWith($"skipped {_case.Main}: ", StringComparison.Ordinal));
        Assert.Contains("2 T3 worktrees left as they are, nothing archived or removed.", stdout);
        Assert.DoesNotContain(t3, stdout);
        Assert.StartsWith($"removed {plain}; ", LineFor(stdout, plain));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, among several targets a T3 worktree is left to T3 and the others decide the exit code")]
    [InlineData("other", 0)]
    [InlineData("no-such-tree", 2)]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, among several targets a T3 worktree is left to T3 and the others decide the exit code")]
    public void AT3WorktreeAmongOthers_IsLeft_AndTheOthersDecideTheExit(string beside, int expected)
    {
        var t3 = _case.AddWorktree("thread", Path.Combine(_case.T3Root, "thread"));
        var other = _case.AddWorktree("other");

        var (code, stdout, _) = _case.Clean("thread", beside);

        Assert.True(code == expected, $"exit {code}, expected {expected}\n{stdout}");
        Assert.True(Directory.Exists(t3));
        Assert.Equal(expected == 0, !Directory.Exists(other));
        Assert.Equal($"{t3} is a T3 worktree: left as it is, nothing archived or removed.", LineFor(stdout, t3));
        Assert.EndsWith("never ask the user to delete one.", stdout.TrimEnd());
    }

    private static Process StartIn(string tree)
    {
        var start = new ProcessStartInfo("cat")
        {
            WorkingDirectory = tree,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
        };
        return Process.Start(start)!;
    }

    private static void Stop(Process? process)
    {
        if (process == null)
            return;
        process.StandardInput.Close();
        process.WaitForExit();
        process.Dispose();
    }
}
