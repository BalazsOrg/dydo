namespace DynaDocs.Tests.Machine.Clean;

using System.Text.Json;
using DynaDocs.Services;
using Dytest.TestTags;
using static CleanCase;

[Collection("Integration")]
public sealed class CleanArchiveTests : IDisposable
{
    private readonly CleanCase _case = new();

    public void Dispose() => _case.Dispose();

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, staged, unstaged and untracked work and dydo's evidence are archived with a manifest and a stderr WARNING, then the worktree is removed; the documented restore brings the tree back")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, staged, unstaged and untracked work and dydo's evidence are archived with a manifest and a stderr WARNING, then the worktree is removed; the documented restore brings the tree back")]
    public void UncommittedWork_IsArchived_AndTheRestoreRecipeBringsItBack()
    {
        var tree = _case.AddWorktree("feature");
        var outside = _case.Machine.Folder("outside");
        Write(outside, "kept.txt", "outside the tree\n");
        Write(tree, "readme.md", "hello\nstaged line\n");
        Git(tree, "add", "readme.md");
        WriteBytes(tree, "logo.bin", [9, 0, 8, 0, 7]);
        WriteBytes(tree, Path.Combine("notes", "todo.bin"), [1, 0, 2, 0, 3]);
        Write(tree, Path.Combine("dydo", "agents", "Ada", "state.md"), "evidence\n");
        Directory.CreateSymbolicLink(Path.Combine(tree, "linked"), outside);
        File.CreateSymbolicLink(Path.Combine(tree, "note-link"), Path.Combine(outside, "kept.txt"));
        var head = _case.Tip("feature");
        var before = Snapshot(tree);
        var started = DateTime.UtcNow.AddSeconds(-1);

        var (code, stdout, stderr) = _case.Clean("feature");

        Assert.Equal(0, code);
        Assert.False(Directory.Exists(tree));
        var entry = Assert.Single(_case.ArchiveEntries());
        var name = System.Text.RegularExpressions.Regex.Match(Path.GetFileName(entry), @"^(\d{8}T\d{6}Z)-feature$");
        Assert.True(name.Success, $"entry {Path.GetFileName(entry)} is not <UTC timestamp>-feature");
        var stamp = DateTime.ParseExact(name.Groups[1].Value, "yyyyMMdd'T'HHmmss'Z'",
            System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal);
        Assert.InRange(stamp, started.AddSeconds(-1), DateTime.UtcNow);
        Assert.StartsWith($"archived and removed {tree} -> {entry}; ", LineFor(stdout, tree));
        Assert.StartsWith($"WARNING: {tree} holds uncommitted work", stderr);
        foreach (var path in new[] { "readme.md", "logo.bin", "notes/todo.bin", "dydo/agents/Ada/state.md", "linked", "note-link", entry })
            Assert.Contains(path, stderr);
        using (var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(entry, "manifest.json"))))
        {
            var root = manifest.RootElement;
            Assert.Equal((tree, "feature", head), (root.GetProperty("worktree").GetString(), root.GetProperty("branch").GetString(), root.GetProperty("head").GetString()));
            Assert.True(DateTime.UtcNow - root.GetProperty("archivedUtc").GetDateTime().ToUniversalTime() < TimeSpan.FromMinutes(5));
            Assert.Equal(["dydo/agents/Ada/state.md:evidence:9", "logo.bin:tracked:5", "notes/todo.bin:untracked:5", "readme.md:tracked:18"],
                root.GetProperty("files").EnumerateArray()
                    .Select(file => $"{file.GetProperty("path")}:{file.GetProperty("kind")}:{file.GetProperty("bytes")}").Order(StringComparer.Ordinal));
        }

        var fresh = Path.Combine(_case.Root, "fresh");
        Git(_case.Main, "worktree", "add", "-q", "--detach", fresh, head);
        Restore(entry, fresh);
        Assert.Equal(before, Snapshot(fresh));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("archiving copied a linked folder from outside the tree, and deleting the tree followed a link into its target")]
    [Trait("Job", "trap: DYD-362 archiving copied a linked folder from outside the tree, and deleting the tree followed a link into its target")]
    public void LinksInTheTree_AreRecordedNotFollowed_AndTheirTargetsSurvive()
    {
        var tree = _case.AddWorktree("feature");
        var outside = _case.Machine.Folder("outside");
        Write(outside, "secret.txt", "outside the tree\n");
        Directory.CreateSymbolicLink(Path.Combine(tree, "linked"), outside);
        Directory.CreateDirectory(Path.Combine(tree, ".claude"));
        Directory.CreateSymbolicLink(Path.Combine(tree, ".claude", "skills"), outside);

        var (code, _, _) = _case.Clean("feature");

        Assert.Equal(0, code);
        Assert.False(Directory.Exists(tree));
        Assert.Equal("outside the tree\n", File.ReadAllText(Path.Combine(outside, "secret.txt")));
        var entry = Assert.Single(_case.ArchiveEntries());
        Assert.Empty(Directory.GetFiles(entry, "secret.txt", SearchOption.AllDirectories));
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(entry, "manifest.json")));
        Assert.Equal([$".claude/skills directory {outside}", $"linked directory {outside}"],
            manifest.RootElement.GetProperty("links").EnumerateArray()
                .Select(link => $"{link.GetProperty("path")} {link.GetProperty("linksTo")} {Path.TrimEndingDirectorySeparator(link.GetProperty("target").GetString()!)}")
                .Order(StringComparer.Ordinal));
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, ignored evidence under <root>/agents/ is archived for the root dydo.json names at HEAD, the one the worktree's dydo.json names, and dydo; blocker 1, build output (bin, obj, node_modules, .vs, any case) need not be, and the line counts the skipped build output")]
    [InlineData("dydo", null, null)]
    [InlineData("docs", """{"structure":{"root":"docs"}}""", null)]
    [InlineData("notes", null, """{"structure":{"root":"./notes"}}""")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, ignored evidence under <root>/agents/ is archived for the root dydo.json names at HEAD, the one the worktree's dydo.json names, and dydo; DYD-3807 blocker 1, build output (bin, obj, node_modules, .vs, any case) need not be, and the line counts the skipped build output")]
    public void EvidenceUnderEveryDydoRoot_IsArchived_ButNotBuildOutput(string root, string? atHead, string? inTree)
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, ".gitignore", $".claude/worktrees/\n.claude/skills/\nnode_modules/\nbin/\ndydo/agents/\n{root}/agents/\n");
        if (atHead != null)
            Write(tree, "dydo.json", atHead);
        Commit(tree, "config");
        if (inTree != null)
            Write(tree, "dydo.json", inTree);
        Write(tree, $"{root}/agents/Ada/state.md", "evidence\n");
        foreach (var build in new[] { "bin/x.dll", "OBJ/y.o", "node_modules/z.js", ".Vs/w.bin" })
            Write(tree, $"{root}/agents/Ada/{build}", "regenerable\n");
        Write(tree, "bin/out.dll", "regenerable\n");

        var (code, stdout, stderr) = _case.Clean("feature");

        Assert.Equal(0, code);
        var entry = Assert.Single(_case.ArchiveEntries());
        Assert.Equal([$"{root}/agents/Ada/state.md"], Directory.GetFiles(Path.Combine(entry, "evidence"), "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(Path.Combine(entry, "evidence"), path).Replace('\\', '/')));
        Assert.Contains("; 4 build-output file(s)", LineFor(stdout, tree));
        Assert.Contains("4 build-output file(s)", stderr);
        Assert.DoesNotContain("out.dll", stderr);
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Contract("dydo-commands-archive-clean.md dydo archive clean, evidence is archived for every dydo root at once: the one dydo.json names at HEAD, the one the worktree's dydo.json names, and dydo")]
    [Trait("Job", "contract: dydo-commands-archive-clean.md dydo archive clean, evidence is archived for every dydo root at once: the one dydo.json names at HEAD, the one the worktree's dydo.json names, and dydo")]
    public void EvidenceUnderThreeDifferentRootsAtOnce_IsAllArchived()
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, ".gitignore", ".claude/worktrees/\n.claude/skills/\nnode_modules/\nbin/\ndydo/agents/\ndocs/agents/\nnotes/agents/\n");
        Write(tree, "dydo.json", """{"structure":{"root":"docs"}}""");
        Commit(tree, "config at HEAD");
        Write(tree, "dydo.json", """{"structure":{"root":"notes"}}""");
        string[] evidence = ["docs/agents/Ada/state.md", "dydo/agents/Ben/state.md", "notes/agents/Cy/state.md"];
        foreach (var path in evidence)
            Write(tree, path, $"evidence of {path}\n");

        var (code, _, _) = _case.Clean("feature");

        Assert.Equal(0, code);
        var entry = Assert.Single(_case.ArchiveEntries());
        var archived = Path.Combine(entry, "evidence");
        Assert.Equal(evidence, Directory.GetFiles(archived, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(archived, path).Replace('\\', '/')).Order(StringComparer.Ordinal));
        Assert.All(evidence, path => Assert.Equal($"evidence of {path}\n", File.ReadAllText(Path.Combine(archived, path))));
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a dydo.json committed as marked UTF-16 was refused at HEAD though the working tree's copy of it was read")]
    [Trait("Job", "trap: DYD-4698 a dydo.json committed as marked UTF-16 was refused at HEAD though the working tree's copy of it was read")]
    public void AUtf16ConfigAtHead_NamesItsEvidenceRoot()
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, ".gitignore", ".claude/worktrees/\n.claude/skills/\ndocs/agents/\n");
        WriteBytes(tree, "dydo.json", [.. System.Text.Encoding.Unicode.GetPreamble(), .. System.Text.Encoding.Unicode.GetBytes("""{"structure":{"root":"docs"}}""")]);
        Commit(tree, "config as UTF-16");
        File.Delete(Path.Combine(tree, "dydo.json"));
        Write(tree, "docs/agents/Ada/state.md", "evidence\n");

        var (code, stdout, _) = _case.Clean("feature");

        Assert.True(code == 0, stdout);
        Assert.True(File.Exists(Path.Combine(Assert.Single(_case.ArchiveEntries()), "evidence", "docs", "agents", "Ada", "state.md")), stdout);
    }

    [Fact]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("a failed archive must remove nothing: no unlinking, no removal, no prune, the branch kept, and the line says failed")]
    [Trait("Job", "trap: DYD-362 a failed archive must remove nothing: no unlinking, no removal, no prune, the branch kept, and the line says failed")]
    public void AnArchiveThatCannotBeWritten_RemovesNothing()
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, "notes.txt", "draft\n");
        var outside = _case.Machine.Folder("outside");
        var link = Path.Combine(tree, ".claude", "skills");
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        Directory.CreateSymbolicLink(link, outside);
        var gone = _case.AddWorktree("gone");
        LinkSafeDelete.DeleteTree(gone);
        Directory.CreateDirectory(Path.GetDirectoryName(_case.ArchiveRoot)!);
        File.WriteAllText(_case.ArchiveRoot, "not a folder");

        var (code, stdout, _) = _case.Clean("feature");

        Assert.Equal(2, code);
        Assert.StartsWith($"failed {tree}: ", LineFor(stdout, tree));
        Assert.EndsWith("branch feature kept (worktree not removed)", LineFor(stdout, tree));
        Assert.Equal("draft\n", File.ReadAllText(Path.Combine(tree, "notes.txt")));
        Assert.NotNull(new DirectoryInfo(link).LinkTarget);
        Assert.True(_case.HasBranch("feature"));
        var list = Git(_case.Main, "worktree", "list", "--porcelain").Text;
        Assert.Contains("branch refs/heads/feature", list);
        Assert.Contains("branch refs/heads/gone", list);
    }

    [Theory]
    [Feature("dydo.archive.clean"), EndToEndTest, Trap("pruning followed a link out of the archive; when <git common dir>/dydo, the archive's .uncommitted folder or the former clean-archive is a link nothing is archived, pruned or listed, and the run says archive not pruned with exit 2")]
    [InlineData(".uncommitted")]
    [InlineData("clean-archive")]
    [InlineData("dydo")]
    [Trait("Job", "trap: DYD-362 pruning followed a link out of the archive; when <git common dir>/dydo, the archive's .uncommitted folder or the former clean-archive is a link nothing is archived, pruned or listed, and the run says archive not pruned with exit 2")]
    public void AnArchiveFolderThatIsALink_IsNeitherWrittenPrunedNorListed(string linked)
    {
        var tree = _case.AddWorktree("feature");
        Write(tree, "notes.txt", "draft\n");
        var outside = _case.Machine.Folder("outside");
        var outsideArchive = linked == "dydo" ? Path.Combine(outside, "clean-archive") : outside;
        var oldEntry = Path.Combine(outsideArchive, "20200101T000000Z-old");
        Write(oldEntry, "tracked.patch", "keep me\n");
        var link = linked switch { "dydo" => Path.Combine(_case.Main, ".git", "dydo"), "clean-archive" => _case.FormerRoot, _ => _case.ArchiveRoot };
        Directory.CreateDirectory(Path.GetDirectoryName(link)!);
        Directory.CreateSymbolicLink(link, outside);

        var (code, stdout, _) = _case.Clean("feature");
        var list = DydoCli.Run("archive", "list");

        Assert.Equal(2, code);
        Assert.StartsWith($"failed {tree}: ", LineFor(stdout, tree));
        Assert.Contains("archive not pruned", stdout);
        Assert.Equal("draft\n", File.ReadAllText(Path.Combine(tree, "notes.txt")));
        Assert.Equal([oldEntry], Directory.GetDirectories(outsideArchive));
        Assert.Equal("keep me\n", File.ReadAllText(Path.Combine(oldEntry, "tracked.patch")));
        Assert.Equal(2, list.Code);
        Assert.DoesNotContain("20200101T000000Z-old", list.Stdout + list.Stderr);
    }

    private static void Restore(string entry, string checkout)
    {
        Git(checkout, "apply", "--whitespace=nowarn", Path.Combine(entry, "tracked.patch"));
        foreach (var folder in new[] { "untracked", "evidence" })
        {
            var from = Path.Combine(entry, folder);
            foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                var to = Path.Combine(checkout, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(file, to);
            }
        }

        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(entry, "manifest.json")));
        foreach (var link in manifest.RootElement.GetProperty("links").EnumerateArray())
        {
            var path = Path.Combine(checkout, link.GetProperty("path").GetString()!);
            var target = link.GetProperty("target").GetString()!;
            if (link.GetProperty("linksTo").GetString() == "directory")
                Directory.CreateSymbolicLink(path, target);
            else
                File.CreateSymbolicLink(path, target);
        }
    }

    private static SortedDictionary<string, string> Snapshot(string tree)
    {
        var entries = new SortedDictionary<string, string>(StringComparer.Ordinal);
        void Walk(string folder)
        {
            foreach (var info in new DirectoryInfo(folder).EnumerateFileSystemInfos())
            {
                var relative = Path.GetRelativePath(tree, info.FullName).Replace('\\', '/');
                if (relative == ".git")
                    continue;
                if (info.LinkTarget != null)
                    entries[relative] = "link " + info.LinkTarget;
                else if (info is DirectoryInfo directory)
                    Walk(directory.FullName);
                else
                    entries[relative] = Convert.ToBase64String(File.ReadAllBytes(info.FullName));
            }
        }

        Walk(tree);
        return entries;
    }
}
