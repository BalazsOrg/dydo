namespace DynaDocs.Tests.Rules;

using System.Text;
using DynaDocs.Services;

/// <summary>
/// No skill in this repository carries an HTML comment (DYD-1909): a comment pollutes a skill when an
/// agent reads it for its purpose, and a credit lives in third-party-notices/ (DYD-1852). This test
/// fails CI on any comment in a skill file that ships, whatever wrote it, so none lands.
/// </summary>
public sealed class SkillTreeCommentTests
{
    [Theory]
    [Trait("Job", "contract: DYD-1852 a credit comment names a licence in parentheses, opens with Credit:, or says a passage was adapted, adopted, ported, vendored or borrowed from somewhere; any other comment is no credit")]
    [InlineData("<!-- Adapted from someone/skills grill at 0123456 (MIT). -->", true)]
    [InlineData("<!-- Adopted unchanged from mattpocock/skills grilling at bbadaa6 (MIT). -->", true)]
    [InlineData("<!-- Proof adapted from t3dotgg/tstack full-send at 1085050 (MIT). -->", true)]
    [InlineData("<!-- Adapted, with changes, from Synthetic Manual. -->", true)]
    [InlineData("<!-- Adapted _from_ Synthetic Manual. -->", true)]
    [InlineData("<!-- _Vendored_ from someone/thing -->", true)]
    [InlineData("<!-- Borrowed from https://example.com/skill -->", true)]
    [InlineData("<!-- Synthetic upstream (Apache-2.0). -->", true)]
    [InlineData("<!-- Credit: Dex Horthy -->", true)]
    [InlineData("<!--\n  Vendored\n  from someone/thing\n-->", true)]
    [InlineData("<!-- Updated timeout from 5 to 10 seconds. -->", false)]
    [InlineData("<!-- see \"Fog of war\": in-scope fog -->", false)]
    [InlineData("<!-- Spec note (BSD-3-Clause-synthetic). -->", false)]
    public void AComment_IsACredit_OnlyByItsText(string text, bool credit)
    {
        var found = Assert.Single(SkillComments.Find($"# Skill\n\n{text}\n", "skills/s/SKILL.md"));

        Assert.Equal(credit, found.IsCredit);
    }

    [Theory]
    [Trait("Job", "contract: DYD-1909 any HTML comment in a skill file is found, wrapped or unclosed; in Markdown, a comment shown in fenced code or an inline code span is an example and is not")]
    [InlineData("SKILL.md", "<!-- dydo's doctrine here is DR 067. -->", 1)]
    [InlineData("SKILL.md", "Prose, then <!-- a note --> and more prose.", 1)]
    [InlineData("SKILL.md", "<!--\n  a wrapped\n  note\n-->", 1)]
    [InlineData("SKILL.md", "<!-- opened and never closed\n\nmore", 1)]
    [InlineData("SKILL.md", "<!-- one --> and <!-- two -->", 2)]
    [InlineData("SKILL.md", "```html\n<!-- an example -->\n```", 0)]
    [InlineData("SKILL.md", "~~~~\n<!-- an example -->\n~~~~", 0)]
    [InlineData("SKILL.md", "   ```\n<!-- an example -->\n```", 0)]
    [InlineData("SKILL.md", "````\n```\n<!-- still inside -->\n````", 0)]
    [InlineData("SKILL.md", "```\n<!-- an unclosed fence runs to the end -->", 0)]
    [InlineData("SKILL.md", "```\n<!-- example -->\n```\n\n<!-- after the fence -->", 1)]
    [InlineData("SKILL.md", "    ```\n<!-- four spaces open no fence -->", 1)]
    [InlineData("SKILL.md", "``` x`y\n<!-- a backtick info string opens no fence -->", 1)]
    [InlineData("SKILL.md", "Write `<!-- this -->` to hide a line.", 0)]
    [InlineData("SKILL.md", "Write ``a ` <!-- this --> b`` here.", 0)]
    [InlineData("SKILL.md", "Write `<!-- this\nwrapped -->` here.", 0)]
    [InlineData("SKILL.md", "One `tick\n\n<!-- a span ends with its paragraph -->`", 1)]
    [InlineData("SKILL.md", "An escaped \\`<!-- not code -->`", 1)]
    [InlineData("SKILL.md", "A lone ` <!-- unmatched tick -->", 1)]
    [InlineData("SKILL.md", "<div>\n~~~\n<!-- maintenance note -->\n~~~\n</div>", 1)]
    [InlineData("SKILL.md", "Stray ` tick\n<!-- note -->\nanother ` tick", 1)]
    [InlineData("SKILL.md", "~~~\r<!-- example -->\r~~~\r<!-- after the fence -->\r", 1)]
    [InlineData("SKILL.md", "> Quoted\n>\n> <!-- quoted note -->", 1)]
    [InlineData("SKILL.md", "> ```\n> <!-- an example -->\n> ```", 0)]
    [InlineData("SKILL.md", "- item\n\n  ```\n  <!-- an example in a list -->\n  ```", 0)]
    [InlineData("SKILL.md", "    <!-- indented code -->", 0)]
    [InlineData("frame.html", "<pre>\n```\n</pre>\n<!-- a fence means nothing outside Markdown -->", 1)]
    [InlineData("frame.html", "<code>`<!-- nor a backtick -->`</code>", 1)]
    [InlineData("SKILL.md", "No comment here: <!- or -> or <-- -->.", 0)]
    public void AnyComment_IsFound_ButNotAnExampleInMarkdownCode(string name, string text, int count)
    {
        Assert.Equal(count, SkillComments.Find(text, "skills/s/" + name).Count);
    }

    [Fact]
    [Trait("Job", "contract: DYD-1909 each comment is reported on the line it starts on, after fences and wrapped comments")]
    public void EachComment_IsReportedOnTheLineItStartsOn()
    {
        const string text = "# Skill\n```\n<!-- example -->\n```\n<!--\nwrapped\n-->\nprose\r\n<!-- last -->\n";

        var found = SkillComments.Find(text, "skills/s/SKILL.md");

        Assert.Equal([(5, "wrapped"), (9, "last")], found.Select(c => (c.Line, c.Text)));
    }

    [Fact]
    [Trait("Job", "trap: DYD-1910 a carriage-return file counted every comment on line 1, and backticks inside a comment blanked its body before the credit check")]
    public void ACommentKeepsItsLineAndBody_WhateverTheLineEndsAndBackticks()
    {
        var found = SkillComments.Find("# Skill\r~~~\r<!-- example -->\r~~~\r<!-- `Adapted from upstream` -->\r", "skills/s/SKILL.md");

        var comment = Assert.Single(found);
        Assert.Equal((5, "`Adapted from upstream`", true), (comment.Line, comment.Text, comment.IsCredit));
    }

    [Fact]
    [Trait("Job", "contract: DYD-1909 no file under skills/ carries an HTML comment; credits live in third-party-notices/, notes in docs, and what an agent needs in skill prose")]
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
        repo.Write("skills/grill/EXAMPLE.md", "# Example\n\n```html\n<!-- shown, not a comment -->\n```\n");

        var (_, comments) = Scan(repo.Root);

        Assert.Equal(
        [
            "skills/grill/ASCII-BE.md:2: <!-- Credit: Plain big upstream -->",
            "skills/grill/BARE16.md:2: <!-- Credit: Bare upstream -->",
            "skills/grill/NOTES:2: <!-- Adapted from someone/skills grill at 0123 (MIT). -->",
            "skills/grill/SKILL.md:3: <!-- Updated the defaults from config/defaults.json to config/override.json. -->",
            "skills/grill/WIDE-BE.md:2: <!-- Credit: Big upstream -->",
            "skills/grill/WIDE-LE.md:2: <!-- Credit: Little upstream -->",
            "skills/grill/WIDE.md:1: <!-- Credit: Synthetic upstream -->",
            "skills/grill/node_modules/kept.md:1: <!-- Credit: Kept upstream -->",
        ], comments.Order(StringComparer.Ordinal));
    }

    [Fact]
    [Trait("Job", "trap: DYD-1887 a heading of characters whose low byte is zero pointed the NUL count at the wrong byte order, and a BOM-less UTF-16 file's comment was missed")]
    public void ABomlessUtf16File_IsReadInTheByteOrderItsLineEndsShow()
    {
        var text = "# " + new string('一', 64) + "\n<!-- Credit: Big upstream -->\n";
        var bytes = new UnicodeEncoding(bigEndian: true, byteOrderMark: false).GetBytes(text);

        Assert.Equal(text, SkillComments.Decode(bytes));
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

        var (files, comments) = Scan(repo.Root);

        Assert.Contains("skills/grill/SKILL.md", GitRunner.Run(repo.Root, "ls-files", "-z", "--cached").Entries);
        Assert.Empty(comments);
        Assert.DoesNotContain("skills/grill/SKILL.md", files);
    }

    // The files git lists under skills/ (tracked, and untracked unless ignored), read without following
    // a link anywhere on their path, and the comments in those that are text.
    private static (List<string> Files, List<string> Comments) Scan(string root)
    {
        var listed = GitRunner.Run(root, "ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", "skills");
        Assert.True(listed.Ok, listed.Error);
        var files = listed.Entries.Distinct().Where(path => !LinkOnPath(root, path)).ToList();
        var comments = files
            .Select(path => (Path: path, Text: File.Exists(Path.Combine(root, path)) ? SkillComments.Decode(File.ReadAllBytes(Path.Combine(root, path))) : null))
            .Where(f => f.Text != null)
            .SelectMany(f => SkillComments.Find(f.Text!, f.Path).Select(c => $"{f.Path}:{c.Line}: {SkillComments.Shown(c.Text)}"))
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
