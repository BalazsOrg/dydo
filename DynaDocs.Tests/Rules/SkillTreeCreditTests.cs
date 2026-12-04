namespace DynaDocs.Tests.Rules;

using System.Text;
using DynaDocs.Commands;

/// <summary>
/// No skill in this repository carries a credit comment (DYD-1852): credits live in
/// third-party-notices/. The guard warns when an agent writes one; this test catches one any other
/// way, a shell command included, before it lands.
/// </summary>
public sealed class SkillTreeCreditTests
{
    // Every regular file under a folder, whatever its name; a link is not followed, so nothing outside
    // the checkout is read.
    private static readonly EnumerationOptions RegularFiles = new()
    {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    [Fact]
    [Trait("Job", "contract: DYD-1852 no file under skills/ carries a credit comment; every credit lives in third-party-notices/")]
    public void NoSkillFileCarriesACreditComment()
    {
        var root = Path.GetDirectoryName(RepositoryFiles.Locate("setup-skills.mjs"))!;
        var skills = Path.Combine(root, "skills");

        var credits = CreditsUnder(skills, root);

        Assert.NotEmpty(Directory.EnumerateFiles(skills, "*", RegularFiles));
        Assert.True(credits.Count == 0,
            "Move each credit to its upstream's file under third-party-notices/ and delete it from the skill:\n" + string.Join("\n", credits));
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-1872 the tree check skipped an extensionless file and a wrapped comment, and printed text a link pointed to")]
    public void TheCheck_ReadsEveryRegularFile_AndFollowsNoLink()
    {
        var scratch = Directory.CreateTempSubdirectory("dydo-skill-tree-");
        try
        {
            var skills = Directory.CreateDirectory(Path.Combine(scratch.FullName, "skills", "grill")).Parent!.FullName;
            var outside = Directory.CreateDirectory(Path.Combine(scratch.FullName, "outside")).FullName;
            File.WriteAllText(Path.Combine(outside, "leak.md"), "<!-- Adapted from outside/secret at 01 (MIT). -->\n");
            File.WriteAllText(Path.Combine(skills, "grill", "NOTES"), "notes\n<!--\n  Adapted from someone/skills grill\n  at 0123 (MIT).\n-->\n");
            try
            {
                File.CreateSymbolicLink(Path.Combine(skills, "grill", "leak.md"), Path.Combine(outside, "leak.md"));
                Directory.CreateSymbolicLink(Path.Combine(skills, "linked"), outside);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Skip.If(true, $"no symbolic links here: {e.Message}"); }

            var credits = CreditsUnder(skills, scratch.FullName);

            Assert.Equal([$"{Path.Combine("skills", "grill", "NOTES")}:2: <!-- Adapted from someone/skills grill at 0123 (MIT). -->"], credits);
        }
        finally
        {
            scratch.Delete(recursive: true);
        }
    }

    private static List<string> CreditsUnder(string folder, string root) =>
        [.. Directory.EnumerateFiles(folder, "*", RegularFiles)
            .Where(f => !f.Split(Path.DirectorySeparatorChar).Contains("node_modules"))
            .Select(f => (File: f, Text: TextOf(f)))
            .Where(f => f.Text != null)
            .SelectMany(f => GuardCommand.SkillCredits(f.Text!).Select(c => $"{Path.GetRelativePath(root, f.File)}:{c.Line}: {c.Credit}"))];

    // A file's text, or null for a binary file (a NUL in its first 8 KiB).
    private static string? TextOf(string path)
    {
        var bytes = File.ReadAllBytes(path);
        return bytes.AsSpan(0, Math.Min(bytes.Length, 8192)).Contains((byte)0) ? null : Encoding.UTF8.GetString(bytes);
    }
}
