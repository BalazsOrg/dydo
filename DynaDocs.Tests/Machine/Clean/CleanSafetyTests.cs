namespace DynaDocs.Tests.Machine.Clean;

using DynaDocs.Commands;
using DynaDocs.Services;
using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanSafetyTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("clean lost work that restore must recover even after Git garbage collection")]
    [InlineData("commit on a detached HEAD")]
    [InlineData("staged version under a newer working one")]
    [InlineData("staged file deleted from the tree")]
    [InlineData("edit hidden by skip-worktree")]
    [InlineData("edit hidden by assume-unchanged")]
    [InlineData("edit under the user's textconv, prefix, color and whitespace settings")]
    [InlineData("edit a clean filter strips")]
    [InlineData("line endings and ident text Git converts")]
    [InlineData("ignored file")]
    [InlineData("intended to add")]
    [InlineData("untracked with git rm --cached")]
    [InlineData("attributes that change how an unchanged file reads")]
    [InlineData("line endings set only in the worktree's own config")]
    [InlineData("folder replaced by a link")]
    [InlineData("folder replaced by a link, staged")]
    [InlineData("file name git could read as a pattern")]
    [Trait("Job", "trap: DYD-1261 and its reviews DYD-3807 and DYD-3882, dydo clean removed each of these with exit 0 and no copy, or one that did not come back; now each comes back from dydo archive restore, after a garbage collection too")]
    public void WorkTheFormerCleanLost_ComesBack(string kind)
    {
        var tree = kind == "commit on a detached HEAD" ? Path.Combine(_case.Root, "loose") : _case.AddWorktree("feature");
        switch (kind)
        {
            case "commit on a detached HEAD":
                Git(_case.Main, "worktree", "add", "-q", "--detach", tree);
                CommitFile(tree, "only.txt", "only here\n");
                break;
            case "staged version under a newer working one":
                Write(tree, "readme.md", "staged\n");
                Git(tree, "add", "readme.md");
                Write(tree, "readme.md", "working\n");
                break;
            case "staged file deleted from the tree":
                Write(tree, "new.txt", "staged only\n");
                Git(tree, "add", "new.txt");
                File.Delete(Path.Combine(tree, "new.txt"));
                break;
            case "edit hidden by skip-worktree" or "edit hidden by assume-unchanged":
                Git(tree, "update-index", kind.EndsWith("skip-worktree", StringComparison.Ordinal) ? "--skip-worktree" : "--assume-unchanged", "readme.md");
                Write(tree, "readme.md", "hidden\n");
                break;
            case "line endings and ident text Git converts":
                Write(tree, ".gitattributes", "*.md text eol=crlf ident\n");
                Write(tree, "readme.md", "lf only\n$Id: mine $\n");
                break;
            case "ignored file":
                Write(tree, ".gitignore", ".env\n");
                Commit(tree, "ignore .env");
                Write(tree, ".env", "KEY=only-here\n");
                break;
            case "intended to add":
                Write(tree, "new.txt", "never staged\n");
                Git(tree, "add", "-N", "new.txt");
                break;
            case "untracked with git rm --cached":
                Git(tree, "rm", "-q", "--cached", "readme.md");
                break;
            case "attributes that change how an unchanged file reads":
                Write(tree, "crlf.txt", "a\r\nb\r\n");
                Commit(tree, "a file with CRLF in the repository");
                Write(tree, ".gitattributes", "*.txt text\n");
                break;
            case "line endings set only in the worktree's own config":
                Git(tree, "config", "extensions.worktreeConfig", "true");
                Git(tree, "config", "--worktree", "core.autocrlf", "true");
                Write(tree, "readme.md", "crlf\r\n");
                break;
            case "folder replaced by a link" or "folder replaced by a link, staged":
                Write(tree, "src/code.txt", "code\n");
                Commit(tree, "a folder");
                Directory.Delete(Path.Combine(tree, "src"), recursive: true);
                Write(_case.Machine.Folder("outside"), "code.txt", "outside the tree\n");
                Directory.CreateSymbolicLink(Path.Combine(tree, "src"), _case.Machine.Folder("outside"));
                if (kind.EndsWith("staged", StringComparison.Ordinal))
                    Git(tree, "add", "-A");
                break;
            case "file name git could read as a pattern":
                Write(tree, ":(glob)x", "odd\n");
                Git(tree, "--literal-pathspecs", "add", ":(glob)x");
                break;
            case "edit a clean filter strips":
                Git(_case.Main, "config", "filter.strip.clean", "sed s/secret/stripped/");
                Write(tree, ".gitattributes", "*.md filter=strip\n");
                Write(tree, "readme.md", "hello\nsecret\n");
                break;
            default:
                File.WriteAllText(Path.Combine(_case.Machine.Home, ".gitconfig"),
                    "[diff \"doc\"]\n\ttextconv = echo converted\n[diff]\n\tnoprefix = true\n[color]\n\tui = always\n[apply]\n\twhitespace = fix\n");
                Write(tree, ".gitattributes", "*.md diff=doc\n");
                Write(tree, "readme.md", "real content  \n");
                break;
        }
        var head = Git(tree, "rev-parse", "HEAD").Text.Trim();
        var before = Work(tree);

        var (code, stdout, stderr) = _case.Clean(tree);

        Assert.True(code == 0, stdout + stderr);
        Assert.False(Directory.Exists(tree));
        Git(_case.Main, "reflog", "expire", "--expire=now", "--all");
        Git(_case.Main, "gc", "-q", "--prune=now");
        Restore(Assert.Single(_case.ArchiveEntries()));
        Assert.Equal(head, Git(tree, "rev-parse", "HEAD").Text.Trim());
        Assert.Equal(before, Work(tree));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, a worktree that changes after its work was archived is not removed; the next run archives the new state and removes it")]
    [InlineData("tracked file")]
    [InlineData("untracked file")]
    [InlineData("archived untracked file")]
    [InlineData("detached commit")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, a worktree that changes after its work was archived is not removed; the next run archives the new state and removes it")]
    public void ATreeThatChangesAfterItWasArchived_IsKept(string change)
    {
        var tree = change == "detached commit" ? Path.Combine(_case.Root, "loose") : _case.AddWorktree("feature");
        if (change == "detached commit")
            Git(_case.Main, "worktree", "add", "-q", "--detach", tree);
        Write(tree, "notes.txt", "draft\n");

        var (code, stdout) = CleanAt("before-clean-delete", tree, () =>
        {
            if (change == "detached commit")
                CommitFile(tree, "late.txt", "late\n");
            else
                Write(tree, change switch { "tracked file" => "readme.md", "untracked file" => "late.txt", _ => "notes.txt" }, "later\n");
        });

        Assert.Equal(2, code);
        Assert.StartsWith($"failed {tree}: ", LineFor(stdout, tree));
        var before = Work(tree);
        var first = Assert.Single(_case.ArchiveEntries());
        var (again, output, _) = _case.Clean(tree);
        Assert.True(again == 0, output);
        Restore(Assert.Single(_case.ArchiveEntries(), entry => entry != first));
        Assert.Equal(before, Work(tree));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, nothing is removed before the copy on disk is proved; a failed write or a damaged copy leaves the worktree whole and no entry or ref behind")]
    [InlineData("damaged copy")]
    [InlineData("damaged patch")]
    [InlineData("damaged after the proof")]
    [InlineData("full disk")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, nothing is removed before the copy on disk is proved; a failed write or a damaged copy leaves the worktree whole and no entry or ref behind")]
    public void ACopyThatIsNotProved_RemovesNothing_AndLeavesNoEntry(string failure)
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, "notes.txt", "draft\n");
        Write(tree, "readme.md", "changed\n");
        var before = Work(tree);

        var (code, stdout) = CleanAt(failure == "damaged after the proof" ? "before-rehearsal" : "before-proof", tree, () =>
        {
            if (failure == "full disk")
                throw new IOException("No space left on device");
            var staging = Assert.Single(Directory.GetDirectories(_case.ArchiveRoot, ".incomplete-*"));
            var damaged = Path.Combine(staging, failure switch { "damaged copy" => "untracked/notes.txt", "damaged patch" => "tracked.patch", _ => "working/readme.md" });
            File.WriteAllText(damaged, File.ReadAllText(damaged).Replace("changed", "chanced", StringComparison.Ordinal).Replace("draft", "drift", StringComparison.Ordinal));
        });

        Assert.Equal(2, code);
        Assert.Contains("nothing was removed", LineFor(stdout, tree));
        Assert.Equal(before, Work(tree));
        Assert.Empty(_case.ArchiveEntries());
        Assert.Equal("", Git(_case.Main, "for-each-ref", "refs/dydo-archive").Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("A configured filter let restore overwrite a tracked path another writer had just created")]
    [Trait("Job", "trap: DYD-4889 restore mistook a checkout collision for a failed filter and forced the checkout")]
    public void AConfiguredFilter_DoesNotLetRestoreOverwriteANewFile(bool laterFilterFails)
    {
        var tree = _case.AddWorktree("feature");
        if (laterFilterFails)
        {
            Write(tree, ".gitattributes", "z.txt filter=locked\n");
            CommitFile(tree, "z.txt", "filtered\n");
        }
        Git(_case.Main, "config", "filter.locked.smudge", "false");
        Git(_case.Main, "config", "filter.locked.required", "true");
        Git(_case.Main, "config", "filter.locked.clean", "cat");
        Write(tree, "readme.md", "staged\n");
        Git(tree, "add", "readme.md");
        Write(tree, "readme.md", "working\n");
        Assert.Equal(0, _case.Clean(tree).Code);
        var id = Path.GetFileName(Assert.Single(_case.ArchiveEntries()));

        var (code, output) = _case.RunAt("before-reconstruct", ["restore", id], () => Write(tree, "readme.md", "someone else's work\n"));

        Assert.True(code == 2, output);
        Assert.Contains("readme.md", output);
        Assert.Equal("someone else's work\n", File.ReadAllText(Path.Combine(tree, "readme.md")));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a failed Git filter blocked restore instead of giving a warning")]
    [Trait("Job", "trap: DYD-3882 the rehearsal passed for a worktree restore then refused, because git's own conversions could veto the restore; a filter that cannot run no longer keeps the work back, and restore says so")]
    public void AFilterThatCannotRun_DoesNotKeepTheWorkBack()
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, ".gitattributes", "*.md filter=locked\n");
        Write(tree, "unchanged.md", "unchanged\n");
        Commit(tree, "a filter");
        Git(_case.Main, "config", "filter.locked.clean", "cat");
        Git(_case.Main, "config", "filter.locked.smudge", "false");
        Git(_case.Main, "config", "filter.locked.required", "true");
        Write(tree, "readme.md", "changed\n");
        var before = Work(tree);

        var (code, stdout, _) = _case.Clean("feature");
        Assert.True(code == 0, stdout);
        var (restored, output) = DydoCli.RunCombined("archive", "restore", Path.GetFileName(Assert.Single(_case.ArchiveEntries())));

        Assert.True(restored == 0, output);
        Assert.Contains("a Git filter could not run", output);
        Assert.DoesNotContain("former dydo clean", output);
        Assert.Equal(before, Work(tree));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, a run stopped at any step leaves the worktree or a finished entry, never a half-written one, and the next run finishes")]
    [InlineData("before-proof", 0)]
    [InlineData("before-clean-delete", 1)]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, a run stopped at any step leaves the worktree or a finished entry, never a half-written one, and the next run finishes")]
    public void ARunThatIsStopped_LosesNothing_AndTheNextOneFinishes(string step, int finished)
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, "notes.txt", "draft\n");
        var before = Work(tree);

        Assert.Throws<NotSupportedException>(() => CleanAt(step, tree, () => throw new NotSupportedException("stopped")));

        Assert.Equal(before, Work(tree));
        Assert.Equal(finished, _case.ArchiveEntries().Count(entry => !Path.GetFileName(entry).StartsWith('.')));
        Directory.CreateDirectory(Path.Combine(_case.ArchiveRoot, ".incomplete-20260101T000000Z-feature-0a1b2c3d"));
        var listed = DydoCli.Run("archive", "list").Stdout;
        Assert.All(_case.ArchiveEntries(), entry => Assert.Contains(Path.GetFileName(entry), listed));
        Assert.Equal(0, _case.Clean("feature").Code);
        Restore(_case.ArchiveEntries()[^1]);
        Assert.Equal(before, Work(tree));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, a second run while one holds the archive changes nothing and says why")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, a second run while one holds the archive changes nothing and says why")]
    public void ASecondRunAtTheSameTime_ChangesNothing()
    {
        var tree = _case.AddWorktree("feature");
        var other = _case.AddWorktree("other");
        Write(other, "notes.txt", "draft\n");
        (int Code, string Text)? second = null;

        var (code, _) = CleanAt("before-clean-delete", tree, () =>
        {
            var warnings = new StringWriter();
            second = (new WorktreeCleaner(_case.Main, new SafeDeleteDependencies(), warnings, warnings).Clean(["other"], all: false, dryRun: false), warnings.ToString());
        });

        Assert.Equal(0, code);
        Assert.Equal(2, second!.Value.Code);
        Assert.Contains("Another dydo archive run", second.Value.Text);
        Assert.Equal("draft\n", File.ReadAllText(Path.Combine(other, "notes.txt")));
        Assert.Empty(_case.ArchiveEntries());
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, a worktree in the middle of a Git operation or with unresolved conflicts is kept with its reason")]
    [InlineData("conflict")]
    [InlineData("merge")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, a worktree in the middle of a Git operation or with unresolved conflicts is kept with its reason")]
    public void AnUnfinishedMerge_KeepsTheTree(string state)
    {
        var tree = _case.AddWorktree("feature");
        CommitFile(tree, "readme.md", "theirs\n");
        CommitFile(_case.Main, "readme.md", "ours\n");
        if (state == "merge")
            GitRunner.Run(tree, "merge", "-q", "master");
        else
        {
            Git(tree, "reset", "-q", "--hard", "HEAD^");
            Write(tree, "readme.md", "stashed\n");
            Git(tree, "stash", "-q");
            Git(tree, "reset", "-q", "--hard", "master");
            GitRunner.Run(tree, "stash", "pop", "-q");
        }

        var (code, stdout, _) = _case.Clean("feature");

        Assert.Equal(2, code);
        Assert.True(Directory.Exists(tree));
        Assert.StartsWith($"skipped {tree}: {(state == "merge" ? "a Git operation is under way there (MERGE_HEAD)" : "it has unresolved conflicts")}; ", LineFor(stdout, tree));
        Assert.EndsWith("branch feature kept (worktree not removed)", LineFor(stdout, tree));
        Assert.Empty(_case.ArchiveEntries());
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("clean pruned another worktree on an unmounted drive")]
    [Trait("Job", "trap: DYD-1261 dydo clean ran git worktree prune, which unregistered every worktree whose folder was away for the moment, such as one on an unmounted drive")]
    public void AnotherTreeWhoseFolderIsAway_KeepsItsRegistration()
    {
        _case.AddWorktree("feature");
        var away = _case.AddWorktree("away");
        Directory.Move(away, away + ".unmounted");

        Assert.Equal(0, _case.Clean("feature").Code);

        Directory.Move(away + ".unmounted", away);
        Assert.Equal("away", Git(away, "symbolic-ref", "--short", "HEAD").Text.Trim());
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean --all skips a worktree whose folder is missing, which may be on a drive that is not mounted; naming it drops its registration")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean --all skips a worktree whose folder is missing, which may be on a drive that is not mounted; naming it drops its registration")]
    public void All_KeepsATreeWhoseFolderIsAway_UntilItIsNamed()
    {
        var away = _case.AddWorktree("away");
        Directory.Move(away, away + ".unmounted");

        var (all, stdout, _) = _case.Clean("--all");
        var registered = Git(_case.Main, "worktree", "list", "--porcelain").Text;
        var named = _case.Clean("away");

        Assert.Equal((0, 0), (all, named.Code));
        Assert.StartsWith($"skipped {away}: its folder is missing", LineFor(stdout, away));
        Assert.Contains("branch refs/heads/away", registered);
        Assert.DoesNotContain("branch refs/heads/away", Git(_case.Main, "worktree", "list", "--porcelain").Text);
    }

    private (int Code, string Stdout) CleanAt(string step, string target, Action action)
    {
        var done = false;
        var dependencies = new SafeDeleteDependencies
        {
            Checkpoint = name =>
            {
                if (name != step || done)
                    return;
                done = true;
                action();
            },
        };
        var (code, stdout, _) = ConsoleCapture.All(() => CliParsing.Parse(ArchiveCommand.Create(_case.Main, dependencies, Console.Out), ["clean", target])
            .Invoke(new System.CommandLine.InvocationConfiguration { EnableDefaultExceptionHandler = false }));
        Assert.True(done, $"the run never reached {step}: {stdout}");
        return (code, stdout);
    }

    private static void Restore(string entry)
    {
        var (code, output) = DydoCli.RunCombined("archive", "restore", Path.GetFileName(entry));
        Assert.True(code == 0, output);
    }

    private static string Work(string tree) =>
        string.Join("\n", Directory.EnumerateFiles(tree, "*", SearchOption.AllDirectories).Where(file => Path.GetFileName(file) != ".git")
            .Order(StringComparer.Ordinal).Select(file => $"{Path.GetRelativePath(tree, file)} {Convert.ToBase64String(File.ReadAllBytes(file))}"))
        + "\n--\n" + Git(tree, "ls-files", "--stage").Text;
}
