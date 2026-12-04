namespace DynaDocs.Tests.Rules;

using System.Text;
using DynaDocs.Services;

/// <summary>
/// No skill in this repository carries a credit comment (DYD-1852): credits live in
/// third-party-notices/. The guard warns when an agent writes one; this test catches one any other
/// way, a shell command included, before it lands.
/// </summary>
public sealed class SkillTreeCreditTests
{
    [Fact]
    [Trait("Job", "contract: DYD-1852 no file under skills/ carries a credit comment; every credit lives in third-party-notices/")]
    public void NoSkillFileCarriesACreditComment()
    {
        var root = Path.GetDirectoryName(RepositoryFiles.Locate("setup-skills.mjs"))!;

        var (files, credits) = Scan(root);

        Assert.NotEmpty(files);
        Assert.True(credits.Count == 0,
            "Move each credit to its upstream's file under third-party-notices/ and delete it from the skill:\n" + string.Join("\n", credits));
    }

    [Fact]
    [Trait("Job", "trap: DYD-1872/DYD-1875 the tree check skipped an extensionless file, a wrapped comment, a UTF-16 file and files under node_modules")]
    public void TheCheck_ReadsEveryFileGitLists_InAnyTextEncoding()
    {
        using var repo = new ScratchRepository();
        repo.Write("skills/grill/NOTES", "notes\n<!--\n  Adapted from someone/skills grill\n  at 0123 (MIT).\n-->\n");
        repo.Write("skills/grill/WIDE.md", "<!-- Credit: Synthetic upstream -->\n", new UnicodeEncoding(bigEndian: false, byteOrderMark: true));
        repo.Write("skills/grill/BARE16.md", "# Bare\n<!-- Credit: Bare upstream -->\n", new UnicodeEncoding(bigEndian: false, byteOrderMark: false));
        repo.Write("skills/grill/node_modules/kept.md", "<!-- Credit: Kept upstream -->\n");
        repo.Write("skills/grill/SKILL.md", "# Grill\n\n<!-- Updated the defaults from config/defaults.json to config/override.json. -->\n");

        var (_, credits) = Scan(repo.Root);

        Assert.Equal(
        [
            "skills/grill/BARE16.md:2: <!-- Credit: Bare upstream -->",
            "skills/grill/NOTES:2: <!-- Adapted from someone/skills grill at 0123 (MIT). -->",
            "skills/grill/WIDE.md:1: <!-- Credit: Synthetic upstream -->",
            "skills/grill/node_modules/kept.md:1: <!-- Credit: Kept upstream -->",
        ], credits.Order(StringComparer.Ordinal));
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-1872/DYD-1875 the tree check printed text a link pointed to, below skills/ or as skills/ itself")]
    public void TheCheck_FollowsNoLink()
    {
        using var repo = new ScratchRepository();
        using var outside = new ScratchRepository();
        outside.Write("leak/SKILL.md", "<!-- Credit: Outside secret -->\n");
        repo.Write("skills/grill/SKILL.md", "# Grill\n");
        try
        {
            File.CreateSymbolicLink(Path.Combine(repo.Root, "skills", "grill", "leak.md"), Path.Combine(outside.Root, "leak", "SKILL.md"));
            Directory.CreateSymbolicLink(Path.Combine(repo.Root, "skills", "linked"), Path.Combine(outside.Root, "leak"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Skip.If(true, $"no symbolic links here: {e.Message}"); }
        repo.Git("add", "-A");
        Directory.Delete(Path.Combine(repo.Root, "skills", "grill"), recursive: true);
        Directory.CreateSymbolicLink(Path.Combine(repo.Root, "skills", "grill"), Path.Combine(outside.Root, "leak"));

        var (_, credits) = Scan(repo.Root);
        using var whole = new ScratchRepository();
        whole.Write("other.md", "# Other\n");
        Directory.CreateSymbolicLink(Path.Combine(whole.Root, "skills"), Path.Combine(outside.Root, "leak"));
        var (_, wholeCredits) = Scan(whole.Root);

        Assert.Empty(credits);
        Assert.Empty(wholeCredits);
    }

    // The files git lists under skills/ (tracked, and untracked unless ignored), read without following
    // a link anywhere on their path, and the credit comments in those that are text.
    private static (List<string> Files, List<string> Credits) Scan(string root)
    {
        var listed = GitRunner.Run(root, "ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", "skills");
        Assert.True(listed.Ok, listed.Error);
        var files = listed.Entries.Distinct().Where(path => !LinkOnPath(root, path)).ToList();
        var credits = files
            .Select(path => (Path: path, Text: File.Exists(Path.Combine(root, path)) ? SkillCreditComments.Decode(File.ReadAllBytes(Path.Combine(root, path))) : null))
            .Where(f => f.Text != null)
            .SelectMany(f => SkillCreditComments.Find(f.Text!).Select(c => $"{f.Path}:{c.Line}: {SkillCreditComments.Shown(c.Credit)}"))
            .ToList();
        return (files, credits);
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
        public ScratchRepository()
        {
            Root = Directory.CreateTempSubdirectory("dydo-skill-tree-").FullName;
            Git("init", "-q");
        }

        public string Root { get; }

        public void Write(string path, string text, Encoding? encoding = null)
        {
            var full = Path.Combine(Root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, text, encoding ?? new UTF8Encoding(false));
        }

        public void Git(params string[] arguments) => Assert.True(GitRunner.Run(Root, arguments).Ok, $"git {string.Join(' ', arguments)}");

        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}
