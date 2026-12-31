namespace DynaDocs.Tests.Docs;

using System.Text;
using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;

public sealed class RepositoryGateTests : IDisposable
{
    private readonly string _gitHome;
    private readonly Dictionary<string, string> _git;

    public RepositoryGateTests()
        : this(FixtureRoot.Path, "gitconfig")
    {
    }

    private RepositoryGateTests(string parent, string configName, Action? cleanup = null)
    {
        _gitHome = FixtureRoot.CreateFolder(parent, "dydo-gate-git-");
        try
        {
            var config = Path.Combine(_gitHome, configName);
            File.WriteAllText(config, "");
            _git = new() { ["GIT_CONFIG_GLOBAL"] = config, ["GIT_CONFIG_NOSYSTEM"] = "1" };
        }
        catch (Exception setup)
        {
            CleanupAfterFailedSetup(setup, cleanup ?? Dispose);
            throw;
        }
    }

    private static void CleanupAfterFailedSetup(Exception setup, Action cleanup)
    {
        try
        {
            cleanup();
        }
        catch (Exception failure)
        {
            throw new AggregateException(setup, failure);
        }
    }

    public void Dispose() => LinkSafeDelete.DeleteTree(_gitHome);

    [Fact]
    [Feature("dydo.assurance"), UnitTest(needs: "an isolated checkout and its tracked files", notBuilt: "the release tool does not run the repository checks"), Trap("a failed config write leaked the new Git home before the caller could dispose it")]
    [Trait("Job", "trap: DYD-3351 a failed config write leaked the new Git home before the caller could dispose it")]
    public void FailedConfigWrite_RemovesOnlyTheNewHome()
    {
        Assert.Throws<DirectoryNotFoundException>(() => new RepositoryGateTests(_gitHome, Path.Combine("missing", "gitconfig")));

        Assert.Empty(Directory.GetDirectories(_gitHome));
        Assert.Equal("", File.ReadAllText(_git["GIT_CONFIG_GLOBAL"]));
    }

    [Fact]
    [Feature("dydo.assurance"), UnitTest(needs: "an isolated checkout and its tracked files", notBuilt: "the release tool does not run the repository checks"), Trap("a failed git init leaked the new repository before the caller could dispose it")]
    [Trait("Job", "trap: DYD-3351 a failed git init leaked the new repository before the caller could dispose it")]
    public void FailedGitInit_RemovesOnlyTheNewRepository()
    {
        File.WriteAllText(_git["GIT_CONFIG_GLOBAL"], "[broken");

        var error = Assert.Throws<Xunit.Sdk.TrueException>(() => new ScratchRepository(_git, _gitHome));

        Assert.Contains("git init", error.Message);
        Assert.Empty(Directory.GetDirectories(_gitHome));
        Assert.Equal("[broken", File.ReadAllText(_git["GIT_CONFIG_GLOBAL"]));
    }

    [Theory]
    [Feature("dydo.assurance"), UnitTest(needs: "an isolated checkout and its tracked files", notBuilt: "the release tool does not run the repository checks"), Trap("a cleanup failure hid the original repository fixture setup error")]
    [Trait("Job", "trap: DYD-3619 a cleanup failure hid the original repository fixture setup error")]
    [InlineData(true)]
    [InlineData(false)]
    public void FailedCleanup_PreservesBothErrorsAndTheirStacks(bool configWrite)
    {
        var cleanup = new IOException("Could not delete the fixture");
        void FailCleanup() => throw cleanup;

        AggregateException error;
        if (configWrite)
        {
            error = Assert.Throws<AggregateException>(() =>
                new RepositoryGateTests(_gitHome, Path.Combine("missing", "gitconfig"), FailCleanup));
            var setup = Assert.IsType<DirectoryNotFoundException>(error.InnerException);
            Assert.Contains("missing", setup.Message);
            Assert.Contains(nameof(RepositoryGateTests) + "..ctor", setup.StackTrace);
        }
        else
        {
            File.WriteAllText(_git["GIT_CONFIG_GLOBAL"], "[broken");
            error = Assert.Throws<AggregateException>(() => new ScratchRepository(_git, _gitHome, FailCleanup));
            var setup = Assert.IsType<Xunit.Sdk.TrueException>(error.InnerException);
            Assert.Contains("git init", setup.Message);
            Assert.Contains(nameof(ScratchRepository) + "..ctor", setup.StackTrace);
        }

        Assert.Equal(2, error.InnerExceptions.Count);
        Assert.Same(cleanup, error.InnerExceptions[1]);
        Assert.Contains(nameof(FailCleanup), cleanup.StackTrace);
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(SkillComments)), Contract("DR 074 (no file under skills/ carries an HTML comment; credits live in third-party-notices/)")]
    [Trait("Job", "contract: DR 074 and DYD-1909 (no file under skills/ carries an HTML comment; credits live in third-party-notices/)")]
    public void NoSkillFileCarriesAComment()
    {
        var root = Path.GetDirectoryName(RepositoryFiles.Locate("setup-skills.mjs"))!;

        var (files, comments) = Scan(root);

        Assert.NotEmpty(files);
        Assert.True(comments.Count == 0,
            "Comments don't belong in skill files. Move a credit to its upstream's file under third-party-notices/, "
            + "a provenance or maintenance note to a doc, a Decision Record or the check that relies on it, and what "
            + "an agent needs into plain skill prose; delete the rest:\n" + string.Join("\n", comments));
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(SkillComments)), Contract("an HTML comment in a skill file fails the gate, wrapped or unclosed; in Markdown a comment shown in fenced code or an inline code span is an example and passes")]
    [Trait("Job", "contract: DYD-1909 (an HTML comment in a skill file fails the gate, wrapped or unclosed; in Markdown a comment shown in fenced code or an inline code span is an example and passes)")]
    [InlineData("SKILL.md", "<!-- dydo's doctrine here is DR 067. -->", 1)]
    [InlineData("SKILL.md", "Prose, then <!-- a note --> and more prose.", 1)]
    [InlineData("SKILL.md", "<!--\n  a wrapped\n  note\n-->", 1)]
    [InlineData("SKILL.md", "<!-- opened and never closed\n\nmore", 1)]
    [InlineData("SKILL.md", "<!-- one --> and <!-- two -->", 2)]
    [InlineData("SKILL.md", "> Quoted\n>\n> <!-- quoted note -->", 1)]
    [InlineData("SKILL.md", "```html\n<!-- an example -->\n```", 0)]
    [InlineData("SKILL.md", "~~~~\n<!-- an example -->\n~~~~", 0)]
    [InlineData("SKILL.md", "````\n```\n<!-- still inside -->\n````", 0)]
    [InlineData("SKILL.md", "```\n<!-- example -->\n```\n\n<!-- after the fence -->", 1)]
    [InlineData("SKILL.md", "    ```\n<!-- four spaces open no fence -->", 1)]
    [InlineData("SKILL.md", "> ```\n> <!-- an example -->\n> ```", 0)]
    [InlineData("SKILL.md", "- item\n\n  ```\n  <!-- an example in a list -->\n  ```", 0)]
    [InlineData("SKILL.md", "Write `<!-- this -->` to hide a line.", 0)]
    [InlineData("SKILL.md", "Write ``a ` <!-- this --> b`` here.", 0)]
    [InlineData("SKILL.md", "One `tick\n\n<!-- a span ends with its paragraph -->`", 1)]
    [InlineData("SKILL.md", "An escaped \\`<!-- not code -->`", 1)]
    [InlineData("frame.html", "<pre>\n```\n</pre>\n<!-- a fence means nothing outside Markdown -->", 1)]
    [InlineData("frame.html", "<code>`<!-- nor a backtick -->`</code>", 1)]
    [InlineData("SKILL.md", "No comment here: <!- or -> or <-- -->.", 0)]
    public void TheGate_FailsOnAComment_ButNotOnAMarkdownExample(string name, string text, int count)
    {
        using var repo = new ScratchRepository(_git);
        repo.Write("skills/s/" + name, "# Skill\n\n" + text + "\n");

        var (_, comments) = Scan(repo.Root);

        Assert.Equal(count, comments.Count);
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(SkillComments)), Trap("the gate skipped an extensionless file, a UTF-16 file with or without a BOM in either byte order, a file under node_modules, and put a carriage-return file's comments on line 1")]
    [Trait("Job", "trap: DYD-1872/DYD-1875/DYD-1887/DYD-1910 the gate skipped an extensionless file, a UTF-16 file with or without a BOM in either byte order, a file under node_modules, and put a carriage-return file's comments on line 1")]
    public void TheGate_ReadsEveryListedFile_InAnyTextEncoding_OnItsLine()
    {
        using var repo = new ScratchRepository(_git);
        repo.Write("skills/grill/NOTES", "notes\n<!--\n  Adapted from someone/skills grill\n  at 0123 (MIT).\n-->\n");
        repo.Write("skills/grill/WIDE.md", "<!-- Credit: Synthetic upstream -->\n", new UnicodeEncoding(false, true));
        repo.Write("skills/grill/WIDE-LE.md", "# Ā\n<!-- Credit: Little upstream -->\n", new UnicodeEncoding(false, false));
        repo.Write("skills/grill/WIDE-BE.md", "# " + new string('一', 64) + "\n<!-- Credit: Big upstream -->\n", new UnicodeEncoding(true, false));
        repo.Write("skills/grill/ASCII-BE.md", "# ASCII\n<!-- Credit: Plain big upstream -->\n", new UnicodeEncoding(true, false));
        repo.Write("skills/grill/node_modules/kept.md", "<!-- Credit: Kept upstream -->\n");
        repo.Git("add", "-f", "--", "skills/grill/node_modules/kept.md");
        repo.Write("skills/grill/CR.md", "# Skill\r~~~\r<!-- example -->\r~~~\r<!-- `Adapted from upstream` -->\r");
        repo.Write("skills/grill/EXAMPLE.md", "# Example\n\n```html\n<!-- shown, not a comment -->\n```\n");

        var (_, comments) = Scan(repo.Root);

        Assert.Equal(
        [
            "skills/grill/ASCII-BE.md:2: <!-- Credit: Plain big upstream -->",
            "skills/grill/CR.md:5: <!-- `Adapted from upstream` -->",
            "skills/grill/NOTES:2: <!-- Adapted from someone/skills grill at 0123 (MIT). -->",
            "skills/grill/WIDE-BE.md:2: <!-- Credit: Big upstream -->",
            "skills/grill/WIDE-LE.md:2: <!-- Credit: Little upstream -->",
            "skills/grill/WIDE.md:1: <!-- Credit: Synthetic upstream -->",
            "skills/grill/node_modules/kept.md:1: <!-- Credit: Kept upstream -->",
        ], comments.Order(StringComparer.Ordinal));
    }

    [SkippableTheory]
    [Feature("dydo.guard"), IntegrationTest(typeof(SkillComments)), Trap("the gate printed text a link pointed to: a linked file, a linked directory, or skills/ itself")]
    [Trait("Job", "trap: DYD-1872/DYD-1875 the gate printed text a link pointed to: a linked file, a linked directory, or skills/ itself")]
    [InlineData("file")]
    [InlineData("directory")]
    [InlineData("root")]
    public void TheGate_FollowsNoLink(string where)
    {
        using var repo = new ScratchRepository(_git);
        using var outside = new ScratchRepository(_git);
        outside.Write("leak/grill/SKILL.md", "<!-- Credit: Outside secret -->\n");
        repo.Write("skills/grill/SKILL.md", "# Grill\n");
        repo.Git("add", "-A");
        var (link, target) = where switch
        {
            "file" => (Path.Combine(repo.Root, "skills", "grill", "SKILL.md"), Path.Combine(outside.Root, "leak", "grill", "SKILL.md")),
            "directory" => (Path.Combine(repo.Root, "skills", "grill"), Path.Combine(outside.Root, "leak", "grill")),
            _ => (Path.Combine(repo.Root, "skills"), Path.Combine(outside.Root, "leak")),
        };
        if (where == "file") File.Delete(link); else Directory.Delete(link, recursive: true);
        try
        {
            if (where == "file") File.CreateSymbolicLink(link, target); else Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Skip.If(true, $"no symbolic links here: {e.Message}"); }

        var (files, comments) = Scan(repo.Root);

        Assert.Empty(comments);
        Assert.DoesNotContain("skills/grill/SKILL.md", files);
    }

    [Fact]
    [Feature("dydo.assurance"), UnitTest(needs: "an isolated checkout and its tracked files", notBuilt: "the release tool does not run the repository checks"), Trap("added three rows to npm/third-party-notices/cursor-pstack.md alone, and no test compared the two copies")]
    [Trait("Job", "trap: DYD-2464 DYD-1684 added three rows to npm/third-party-notices/cursor-pstack.md alone, and no test compared the two copies")]
    public void TheRootAndNpmNoticeFolders_HoldTheSameFiles_ByteForByte()
    {
        var root = Path.GetDirectoryName(RepositoryFiles.Locate("third-party-notices", "README.md"))!;
        var npm = Path.Combine(Path.GetDirectoryName(root)!, "npm", "third-party-notices");
        var rootFiles = Names(root);
        var npmFiles = Names(npm);

        var drift = rootFiles.Except(npmFiles).Select(name => $"{name}: only in third-party-notices/")
            .Concat(npmFiles.Except(rootFiles).Select(name => $"{name}: only in npm/third-party-notices/"))
            .Concat(rootFiles.Intersect(npmFiles)
                .Where(name => !File.ReadAllBytes(Path.Combine(root, name)).SequenceEqual(File.ReadAllBytes(Path.Combine(npm, name))))
                .Select(name => $"{name}: the two copies differ"))
            .ToList();

        Assert.NotEmpty(rootFiles);
        Assert.True(drift.Count == 0,
            "third-party-notices/ and npm/third-party-notices/ must stay identical: make the same edit in both.\n" + string.Join("\n", drift));
    }

    private static string[] Names(string directory) =>
        Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(directory, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ToArray();

    private (List<string> Files, List<string> Comments) Scan(string root)
    {
        var listed = GitRunner.RunIsolated(root, _git,"ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", "skills");
        Assert.True(listed.Ok, listed.Error);
        var files = listed.Entries.Distinct().Where(path => !LinkOnPath(root, path)).ToList();
        var comments = files
            .Select(path => (Path: path, Text: File.Exists(Path.Combine(root, path)) ? SkillComments.Decode(File.ReadAllBytes(Path.Combine(root, path))) : null))
            .Where(file => file.Text != null)
            .SelectMany(file => SkillComments.Find(file.Text!, file.Path).Select(c => $"{file.Path}:{c.Line}: {SkillComments.Shown(c.Text)}"))
            .ToList();
        return (files, comments);
    }

    private static bool LinkOnPath(string root, string path)
    {
        var current = root;
        foreach (var part in path.Split('/'))
        {
            current = Path.Combine(current, part);
            FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (info.LinkTarget != null)
                return true;
        }
        return false;
    }

    private sealed class ScratchRepository : IDisposable
    {
        private readonly IReadOnlyDictionary<string, string> _git;

        public ScratchRepository(IReadOnlyDictionary<string, string> git, string? parent = null, Action? cleanup = null)
        {
            _git = git;
            Root = FixtureRoot.CreateFolder(parent ?? FixtureRoot.Path, "dydo-skill-tree-");
            try
            {
                Git("init", "-q");
            }
            catch (Exception setup)
            {
                CleanupAfterFailedSetup(setup, cleanup ?? Dispose);
                throw;
            }
        }

        public string Root { get; }

        public void Write(string path, string text, Encoding? encoding = null)
        {
            var full = Path.Combine(Root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text, encoding ?? new UTF8Encoding(false));
        }

        public void Git(params string[] arguments) => Assert.True(GitRunner.RunIsolated(Root, _git, arguments).Ok, $"git {string.Join(' ', arguments)}");

        public void Dispose() => LinkSafeDelete.DeleteTree(Root);
    }
}
