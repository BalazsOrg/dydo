namespace DynaDocs.Tests.Docs;

using DynaDocs.Tests.Integration;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class TokenLimitProjectTests : IDisposable
{
    private const string Valid = """{"version":1,"structure":{"root":"dydo"},"tokenLimit":{"tokens":100,"ignoreFile":"limit.ignore"}}""";
    private const string Broken = """{"version":1,"structure":{"root":"dydo"},""";

    private readonly DocsCase _docs = new();

    public void Dispose() => _docs.Dispose();

    [Theory]
    [Feature("dydo.token-limit"), EndToEndTest, Contract("a valid dydo.json above a repository still sets its token limit and ignore file")]
    [InlineData("nested repository")]
    [InlineData("side by side")]
    [InlineData("linked worktree")]
    [InlineData("submodule")]
    [InlineData("docs repository")]
    [Trait("Job", "contract: DYD-4699 1 (a valid dydo.json above a repository still sets its token limit and ignore file)")]
    public void AValidOuterConfig_SetsTheLimitAndTheIgnoreFile(string layout)
    {
        var target = Arrange(layout);
        _docs.WriteFile("limit.ignore", $"# Generated.\n{Path.GetRelativePath(_docs.Root, target).Replace('\\', '/')}/generated.txt\n");
        _docs.WriteFile("dydo.json", Valid);

        var (code, output) = _docs.Run("token-limit", "--base", "origin/main");

        Assert.True(code == 1, $"{layout}: exit {code}\n{output}");
        Assert.Contains("big.txt is 300 tokens", output);
        Assert.Contains("100-token", output);
        Assert.DoesNotContain("generated.txt is", output);
    }

    [Theory]
    [Feature("dydo.token-limit"), EndToEndTest, Contract("a broken dydo.json outside the command's repository is named in a warning and passed over")]
    [InlineData("nested repository", "malformed")]
    [InlineData("nested repository", "unreadable")]
    [InlineData("side by side", "malformed")]
    [InlineData("submodule", "malformed")]
    [InlineData("docs repository", "malformed")]
    [Trait("Job", "contract: DYD-4699 2 (a broken dydo.json outside the command's repository is named in a warning and passed over)")]
    public void ABrokenConfigOutsideTheRepository_IsNamedAndPassedOver(string layout, string how)
    {
        if (how == "unreadable" && OperatingSystem.IsWindows()) return;
        Arrange(layout);
        var config = _docs.WriteFile("dydo.json", how == "malformed" ? Broken : Valid);
        if (!OperatingSystem.IsWindows() && how == "unreadable")
            File.SetUnixFileMode(config, UnixFileMode.None);

        var (code, output) = _docs.Run("token-limit", "--base", "origin/main");

        Assert.True(code == 0, $"{layout}: exit {code}\n{output}");
        Assert.Contains("warning: ", output);
        Assert.Contains("dydo.json", output);
        Assert.Contains("over 5000 tokens", output);
    }

    [Theory]
    [Feature("dydo.token-limit"), EndToEndTest, Contract("a broken dydo.json outside pr-ready's repository does not stop it, the explains warnings included")]
    [InlineData("nested repository")]
    [InlineData("side by side")]
    [InlineData("submodule")]
    [InlineData("docs repository")]
    [Trait("Job", "contract: DYD-4699 2 (a broken dydo.json outside pr-ready's repository does not stop it, the explains warnings included)")]
    public void PrReadyIsNotStoppedByABrokenConfigOutsideTheRepository(string layout)
    {
        Arrange(layout);
        _docs.WriteFile("dydo.json", Broken);

        var (_, output) = _docs.Run("pr-ready", "--base", "origin/main");

        Assert.Contains("warning: ", output);
        Assert.DoesNotContain(output.Split('\n'), line => line.StartsWith("not ready:", StringComparison.Ordinal) && line.Contains("dydo.json"));
    }

    [Theory]
    [Feature("dydo.token-limit"), EndToEndTest, Contract("a broken dydo.json inside the command's own repository is an error")]
    [InlineData("nested repository with its own")]
    [InlineData("linked worktree")]
    [Trait("Job", "contract: DYD-4699 3 (a broken dydo.json inside the command's own repository is an error)")]
    public void ABrokenConfigInsideTheRepository_IsAnError(string layout)
    {
        Arrange(layout);
        if (layout == "linked worktree")
            _docs.WriteFile("dydo.json", Broken);
        else
        {
            _docs.WriteFile("dydo.json", Valid);
            _docs.WriteFile("vendor/dydo.json", Broken);
        }

        var (code, output) = _docs.Run("token-limit", "--base", "origin/main");

        Assert.True(code == 2, $"{layout}: exit {code}\n{output}");
        Assert.Contains("dydo.json", output);
    }

    [Theory]
    [Feature("dydo.token-limit"), EndToEndTest, Contract("DR 069 (without a dydo.json the limit is 5,000 tokens)")]
    [InlineData("nested repository")]
    [InlineData("side by side")]
    [InlineData("linked worktree")]
    [InlineData("submodule")]
    [InlineData("docs repository")]
    [Trait("Job", "contract: DR 069 (without a dydo.json the limit is 5,000 tokens)")]
    public void WithoutAnOuterConfig_TheDefaultLimitHolds(string layout)
    {
        Arrange(layout);
        File.Delete(_docs.At("dydo.json"));

        var (code, output) = _docs.Run("token-limit", "--base", "origin/main");

        Assert.True(code == 0, $"{layout}: exit {code}\n{output}");
        Assert.DoesNotContain("warning: ", output);
        Assert.Contains("over 5000 tokens", output);
    }

    [Theory]
    [Feature("dydo.token-limit"), EndToEndTest, Trap("a dydo.json that could not be opened ended token-limit and validate in a stack trace and exit 1")]
    [InlineData("token-limit", "held open by another program")]
    [InlineData("token-limit", "without read permission")]
    [InlineData("validate", "held open by another program")]
    [InlineData("validate", "without read permission")]
    [Trait("Job", "trap: DYD-4698 a dydo.json that could not be opened ended token-limit and validate in a stack trace and exit 1")]
    public void AnUnopenableDydoJson_IsNamedOnOneLine(string command, string how)
    {
        if (how == "without read permission" && OperatingSystem.IsWindows()) return;
        _docs.Repository(".");
        var config = _docs.At("dydo.json");
        using var held = how == "held open by another program"
            ? new FileStream(config, FileMode.Open, FileAccess.ReadWrite, FileShare.None)
            : null;
        if (!OperatingSystem.IsWindows() && how == "without read permission")
            File.SetUnixFileMode(config, UnixFileMode.None);

        var (code, output) = _docs.Run(command);

        Assert.True(code == 2, $"exit {code}\n{output}");
        var line = Assert.Single(output.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("dydo.json", line);
    }

    private string Arrange(string layout)
    {
        var target = layout switch
        {
            "side by side" => _docs.Repository("app"),
            "linked worktree" => _docs.LinkedWorktree("side"),
            "submodule" => _docs.Submodule("vendor"),
            "docs repository" => DocsRepository(),
            _ => NestedRepository(),
        };
        PushedRepository.Git(target, "update-ref", "refs/remotes/origin/main", "HEAD");
        File.WriteAllText(Path.Combine(target, "big.txt"), new string('x', 1200));
        File.WriteAllText(Path.Combine(target, "generated.txt"), new string('x', 1200));
        Environment.CurrentDirectory = target;
        return target;
    }

    private string NestedRepository()
    {
        _docs.Repository(".");
        return _docs.Repository("vendor");
    }

    private string DocsRepository()
    {
        _docs.WriteFile(".gitignore", "dydo/\n");
        _docs.Repository(".");
        return _docs.Repository("dydo");
    }
}
