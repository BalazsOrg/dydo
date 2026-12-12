namespace DynaDocs.Tests.Rules;

/// <summary>
/// The root third-party-notices/ folder ships in the NuGet package and npm/third-party-notices/ in
/// the npm package; they are one folder kept in two places (DYD-1852). Nothing copied one into the
/// other, so an edit to one copy alone shipped different notices from the two packages (DYD-2464).
/// This test fails CI on any file that is missing from, or differs in, either copy.
/// </summary>
public sealed class ThirdPartyNoticesLockstepTests
{
    [Fact]
    [Trait("Job", "trap: DYD-2464 DYD-1684 added three rows to npm/third-party-notices/cursor-pstack.md alone, and no test compared the two copies")]
    public void TheRootAndNpmNoticeFolders_HoldTheSameFiles_ByteForByte()
    {
        var root = Path.GetDirectoryName(RepositoryFiles.Locate("third-party-notices", "README.md"))!;
        var npm = Path.Combine(Path.GetDirectoryName(root)!, "npm", "third-party-notices");

        var rootFiles = Names(root);
        var npmFiles = Names(npm);
        Assert.NotEmpty(rootFiles);

        var drift = rootFiles.Except(npmFiles).Select(name => $"{name}: only in third-party-notices/")
            .Concat(npmFiles.Except(rootFiles).Select(name => $"{name}: only in npm/third-party-notices/"))
            .Concat(rootFiles.Intersect(npmFiles)
                .Where(name => !File.ReadAllBytes(Path.Combine(root, name)).SequenceEqual(File.ReadAllBytes(Path.Combine(npm, name))))
                .Select(name => $"{name}: the two copies differ"))
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.True(drift.Count == 0,
            "third-party-notices/ and npm/third-party-notices/ must stay identical: make the same edit in both.\n"
            + string.Join("\n", drift));
    }

    private static string[] Names(string directory) =>
        Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(directory, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ToArray();
}
