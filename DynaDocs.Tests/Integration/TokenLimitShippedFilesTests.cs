namespace DynaDocs.Tests.Integration;

using DynaDocs.Commands;
using DynaDocs.Services;
using Dytest.TestTags;
using static DynaDocs.Tests.Integration.PushedRepository;

[Collection("Integration")]
public sealed class TokenLimitShippedFilesTests : IDisposable
{
    private const string Shipped = "skills/productivity/animatic/kit/house.css";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "dydo-shipped-" + Guid.NewGuid().ToString("N"));
    private readonly string _tree;

    public TokenLimitShippedFilesTests()
    {
        _tree = Path.Combine(_root, "tree");
        Create(_tree, Path.Combine(_root, "origin.git"));
        Git(_tree, "config", "core.autocrlf", "false");
        Git(_tree, "update-ref", "refs/remotes/origin/base", "HEAD");
    }

    public void Dispose() => LinkSafeDelete.DeleteTree(_root);

    [Fact]
    [Feature("dydo.token-limit"), IntegrationTest(typeof(TokenLimitCommand)), Contract("a project's first pull request passes the token limit with every skill file as dydo ships it")]
    [Trait("Job", "contract: DYD-4364, a project's first pull request passes the token limit with every skill file as dydo ships it")]
    public async Task EveryShippedFile_AsShipped_IsWithinTheLimit()
    {
        var copied = 0;
        foreach (var path in Tracked().Where(IsShipped))
        {
            Write(path, File.ReadAllBytes(Path.Combine(Repository, path)));
            copied++;
        }
        Commit(_tree, "Adopt dydo's skills");

        var (exit, _, stderr) = await Gate();

        Assert.True(exit == 0, stderr);
        Assert.True(copied > 200, $"{copied} files were copied");
    }

    [Fact]
    [Feature("dydo.token-limit"), IntegrationTest(typeof(TokenLimitCommand)), Edge("a checkout with Windows line endings holds the same shipped file")]
    [Trait("Job", "edge: DYD-4364, a checkout with Windows line endings holds the same shipped file")]
    public async Task AShippedFileWithWindowsLineEndings_IsWithinTheLimit()
    {
        var text = File.ReadAllText(Path.Combine(Repository, Shipped)).Replace("\r\n", "\n");
        Write(Shipped, System.Text.Encoding.UTF8.GetBytes(text.Replace("\n", "\r\n")));
        Commit(_tree, "Adopt a skill");

        var (exit, _, stderr) = await Gate();

        Assert.True(exit == 0, stderr);
    }

    [Theory]
    [Feature("dydo.token-limit"), IntegrationTest(typeof(TokenLimitCommand)), Trap("only the shipped bytes at the shipped path pass, never in dydo's own repository, where nobody but dydo answers for them")]
    [InlineData(Shipped, "\n/* ours */\n", false)]
    [InlineData("styles/house.css", "", false)]
    [InlineData(Shipped, "", true)]
    [Trait("Job", "trap: DYD-4364, only the shipped bytes at the shipped path pass, never in dydo's own repository, where nobody but dydo answers for them")]
    public async Task AnyOtherLargeFile_IsStillOverTheLimit(string path, string added, bool inDydosOwnRepository)
    {
        Write(path, [.. File.ReadAllBytes(Path.Combine(Repository, Shipped)), .. System.Text.Encoding.UTF8.GetBytes(added)]);
        if (inDydosOwnRepository)
            Write("DynaDocs.csproj", "<Project />"u8.ToArray());
        Commit(_tree, "Change a style sheet");

        var (exit, _, stderr) = await Gate();

        Assert.Equal(1, exit);
        Assert.Contains($"{path} is 53", stderr);
    }

    private static string Repository => IntegrationTestBase.RepositoryRoot();

    private static bool IsShipped(string path) =>
        (path.StartsWith("skills/", StringComparison.Ordinal) || path.StartsWith("third-party-notices/", StringComparison.Ordinal) || path == "setup-skills.mjs")
        && !path.StartsWith("skills/engineering/dydo-principles/", StringComparison.Ordinal)
        && !path.Split('/').Any(folder => folder is "test" or "tests");

    private static IEnumerable<string> Tracked() =>
        Git(Repository, "ls-files").Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private Task<(int exitCode, string stdout, string stderr)> Gate() =>
        ConsoleCapture.AllAsync(() => TokenLimitCommand.Create().Parse([_tree, "--base", "origin/base"]).InvokeAsync());

    private void Write(string path, byte[] content)
    {
        var file = Path.Combine(_tree, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, content);
    }
}
