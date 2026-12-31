namespace DynaDocs.Tests.Commands;

using DynaDocs.Utils;
using Dytest.TestTags;

public sealed class ScopeSelectionTests
{
    [Fact]
    [Feature("dydo.docs"), IntegrationTest(typeof(PathContainment.ScopeSelection)), Trap("alternate-case documents and folders repeatedly enumerate their shared parent")]
    [Trait("Job", "trap: DYD-1820 alternate-case documents and folders repeatedly enumerate their shared parent")]
    public void DirectoryScope_ReadsTheParentOnceAcrossDocumentsAndFolders()
    {
        var root = Path.GetFullPath("docs");
        var reads = new List<string>();
        var visits = 0;
        var selection = new PathContainment.ScopeSelection(Path.Combine(root, "GUIDES"), Entries);

        var docs = new[] { "Guides/a.md", "Guides/b.md", "Guides/sub/c.md", "Other/d.md" };
        var folders = new[] { "Guides", "Guides/sub", "Other" };
        Assert.Equal(["Guides/a.md", "Guides/b.md", "Guides/sub/c.md"], docs.Where(InScope));
        Assert.Equal(["Guides", "Guides/sub"], folders.Where(InScope));
        Assert.Equal([root], reads);
        Assert.Equal(4, visits);

        bool InScope(string path) => selection.Contains(Path.Combine(root, path));

        IEnumerable<string> Entries(string parent)
        {
            reads.Add(parent);
            foreach (var name in new[] { "Other", "Notes", "Guides", "Reference" })
            {
                visits++;
                yield return Path.Combine(parent, name);
            }
        }
    }

    [Fact]
    [Feature("dydo.docs"), IntegrationTest(typeof(PathContainment.ScopeSelection)), Trap("exact spelling triggers unnecessary directory reads")]
    [Trait("Job", "trap: DYD-1820 exact spelling triggers unnecessary directory reads")]
    public void ExactSpelling_NeedsNoListing()
    {
        var folder = new PathContainment.ScopeSelection("docs/Guides", UnexpectedListing);
        var file = new PathContainment.ScopeSelection("docs/Guides/a.md", UnexpectedListing);

        Assert.True(folder.Contains("docs/Guides/sub/a.md"));
        Assert.True(file.MatchesFile("docs/Guides/a.md"));

        static IEnumerable<string> UnexpectedListing(string parent) =>
            throw new InvalidOperationException($"Unexpected listing of {parent}");
    }

    [Fact]
    [Feature("dydo.docs"), IntegrationTest(typeof(PathContainment.ScopeSelection)), Trap("an incomplete listing hides a distinct sibling for the rest of the pass")]
    [Trait("Job", "trap: DYD-1820 an incomplete listing hides a distinct sibling for the rest of the pass")]
    public void DirectoryScope_RetriesAfterPartialEnumerationAndKeepsOnlyTheCompleteListing()
    {
        var attempts = 0;
        var selection = new PathContainment.ScopeSelection("docs/guides", Entries);

        Assert.True(selection.Contains("docs/Guides/a.md"));
        Assert.False(selection.Contains("docs/Guides/b.md"));
        Assert.False(selection.Contains("docs/Guides/c.md"));
        Assert.True(selection.Contains("docs/guides/d.md"));
        Assert.Equal(2, attempts);

        IEnumerable<string> Entries(string parent)
        {
            attempts++;
            yield return Path.Combine(parent, "Guides");
            if (attempts == 1)
                throw new IOException("Listing interrupted");
            yield return Path.Combine(parent, "guides");
        }
    }

    [Fact]
    [Feature("dydo.docs"), IntegrationTest(typeof(PathContainment.ScopeSelection)), Trap("a stale file selection misses a case twin created by a rename")]
    [Trait("Job", "trap: DYD-1820 a stale file selection misses a case twin created by a rename")]
    public void FileScope_NewPassSeesTheRenamedSibling()
    {
        var root = Path.GetFullPath("docs");
        var folder = Path.Combine(root, "Guides");
        var reads = new List<string>();
        var names = new[] { "Guide.md", "draft.md" };
        var before = new PathContainment.ScopeSelection("docs/GUIDES/guide.md", Entries);
        Assert.False(before.MatchesFile("docs/Guides/draft.md"));
        Assert.True(before.MatchesFile("docs/Guides/Guide.md"));
        Assert.Equal([root, folder], reads);

        names[1] = "guide.md";
        var after = new PathContainment.ScopeSelection("docs/GUIDES/guide.md", Entries);
        Assert.False(after.MatchesFile("docs/Guides/Guide.md"));
        Assert.True(after.MatchesFile("docs/Guides/guide.md"));
        Assert.Equal([root, folder, root, folder], reads);

        IEnumerable<string> Entries(string parent)
        {
            reads.Add(parent);
            if (parent == root)
                return [folder];
            Assert.Equal(folder, parent);
            return names.Select(name => Path.Combine(parent, name));
        }
    }
}
