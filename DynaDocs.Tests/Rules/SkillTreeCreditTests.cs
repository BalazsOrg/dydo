namespace DynaDocs.Tests.Rules;

using System.Text;
using DynaDocs.Services;

/// <summary>
/// No skill in this repository carries a credit comment (DYD-1852): credits live in
/// third-party-notices/. This test fails CI on any credit comment in a skill file that ships, whatever
/// wrote it, so none lands.
/// </summary>
public sealed class SkillTreeCreditTests
{
    [Theory]
    [Trait("Job", "contract: DYD-1852 a credit comment names a licence in parentheses, opens with Credit:, or says a passage was adapted, adopted, ported, vendored or borrowed from somewhere; a skill without one passes")]
    [InlineData("<!-- Adapted from someone/skills grill at 0123456 (MIT). -->", true)]
    [InlineData("<!-- Adopted unchanged from mattpocock/skills grilling at bbadaa6 (MIT). -->", true)]
    [InlineData("<!-- Proof adapted from t3dotgg/tstack full-send at 1085050 (MIT). -->", true)]
    [InlineData("<!-- Adapted, with changes, from Synthetic Manual. -->", true)]
    [InlineData("<!-- Borrowed from https://example.com/skill -->", true)]
    [InlineData("<!-- Synthetic upstream (Apache-2.0). -->", true)]
    [InlineData("<!-- Credit: Dex Horthy -->", true)]
    [InlineData("<!--\n  Vendored\n  from someone/thing\n-->", true)]
    [InlineData("<!-- Updated timeout from 5 to 10 seconds. -->", false)]
    [InlineData("<!-- see \"Fog of war\": in-scope fog -->", false)]
    [InlineData("<!-- Spec note (BSD-3-Clause-synthetic). -->", false)]
    [InlineData("Credit: Synthetic upstream, in prose outside a comment.", false)]
    public void ACreditComment_IsFound(string text, bool credit)
    {
        Assert.Equal(credit, SkillCreditComments.Find($"# Skill\n\n{text}\n").Count == 1);
    }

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
        repo.Write("skills/grill/WIDE-LE.md", "# Ā\n<!-- Credit: Little upstream -->\n", new UnicodeEncoding(bigEndian: false, byteOrderMark: false));
        repo.Write("skills/grill/WIDE-BE.md", "# Ā\n<!-- Credit: Big upstream -->\n", new UnicodeEncoding(bigEndian: true, byteOrderMark: false));
        repo.Write("skills/grill/ASCII-BE.md", "# ASCII\n<!-- Credit: Plain big upstream -->\n", new UnicodeEncoding(bigEndian: true, byteOrderMark: false));
        repo.Write("skills/grill/node_modules/kept.md", "<!-- Credit: Kept upstream -->\n");
        repo.Write("skills/grill/SKILL.md", "# Grill\n\n<!-- Updated the defaults from config/defaults.json to config/override.json. -->\n");

        var (_, credits) = Scan(repo.Root);

        Assert.Equal(
        [
            "skills/grill/ASCII-BE.md:2: <!-- Credit: Plain big upstream -->",
            "skills/grill/BARE16.md:2: <!-- Credit: Bare upstream -->",
            "skills/grill/NOTES:2: <!-- Adapted from someone/skills grill at 0123 (MIT). -->",
            "skills/grill/WIDE-BE.md:2: <!-- Credit: Big upstream -->",
            "skills/grill/WIDE-LE.md:2: <!-- Credit: Little upstream -->",
            "skills/grill/WIDE.md:1: <!-- Credit: Synthetic upstream -->",
            "skills/grill/node_modules/kept.md:1: <!-- Credit: Kept upstream -->",
        ], credits.Order(StringComparer.Ordinal));
    }

    // Each case tracks skills/grill/SKILL.md (and a leaf link for "file"), then puts a link where git
    // still lists tracked paths: the file itself, its directory, or skills/ itself.
    [SkippableTheory]
    [Trait("Job", "trap: DYD-1872/DYD-1875 the tree check printed text a link pointed to: a linked file, a linked directory, or skills/ itself")]
    [InlineData("file")]
    [InlineData("directory")]
    [InlineData("root")]
    public void TheCheck_FollowsNoLink(string where)
    {
        using var repo = new ScratchRepository();
        using var outside = new ScratchRepository();
        outside.Write("leak/grill/SKILL.md", "<!-- Credit: Outside secret -->\n");
        repo.Write("skills/grill/SKILL.md", "# Grill\n");
        repo.Git("add", "-A");
        var link = where switch
        {
            "file" => Path.Combine(repo.Root, "skills", "grill", "SKILL.md"),
            "directory" => Path.Combine(repo.Root, "skills", "grill"),
            _ => Path.Combine(repo.Root, "skills"),
        };
        var target = where switch
        {
            "file" => Path.Combine(outside.Root, "leak", "grill", "SKILL.md"),
            "directory" => Path.Combine(outside.Root, "leak", "grill"),
            _ => Path.Combine(outside.Root, "leak"),
        };
        if (where == "file") File.Delete(link); else Directory.Delete(link, recursive: true);
        try
        {
            if (where == "file") File.CreateSymbolicLink(link, target); else Directory.CreateSymbolicLink(link, target);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Skip.If(true, $"no symbolic links here: {e.Message}"); }

        var (files, credits) = Scan(repo.Root);

        Assert.Contains("skills/grill/SKILL.md", GitRunner.Run(repo.Root, "ls-files", "-z", "--cached").Entries);
        Assert.Empty(credits);
        Assert.DoesNotContain("skills/grill/SKILL.md", files);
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
