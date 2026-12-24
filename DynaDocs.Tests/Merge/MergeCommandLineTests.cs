namespace DynaDocs.Tests.Merge;

using DynaDocs.Commands;
using Dytest.TestTags;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// <c>dydo merge &lt;pr&gt; --match-head-commit &lt;sha&gt; --match-base-commit &lt;tip&gt; [--dry-run]</c> as an
/// officer types it, parsed by the command itself and run from the checkout
/// (dydo/reference/dydo-commands-delivery.md, <c>dydo merge</c>): both pins are required full
/// 40-character SHAs, validated before any network call, the head pin first.
/// </summary>
[Collection("Integration")]
public sealed class MergeCommandLineTests : IDisposable
{
    private const string BaseRefusal = "refused: --match-base-commit takes the full 40-character SHA of the target branch tip you pinned";
    private const string HeadRefusal = "refused: --match-head-commit takes the full 40-character SHA";

    private readonly MergeScenario _s = new();
    private readonly string _originalDirectory = Environment.CurrentDirectory;

    public void Dispose()
    {
        Environment.CurrentDirectory = _originalDirectory;
        _s.Dispose();
    }

    private (int Exit, string Stdout, string Stderr) Invoke(params string[] args)
    {
        Environment.CurrentDirectory = _s.Root;
        return ConsoleCapture.All(() => MergeCommand.Create(_s.Sources).Parse(args).Invoke());
    }

    private static string[] Pins(string? head, string? pin) =>
    [
        .. head == null ? Array.Empty<string>() : ["--match-head-commit", head],
        .. pin == null ? Array.Empty<string>() : ["--match-base-commit", pin]
    ];

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("the command line merges the PR it names, from the current checkout")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (the command line merges the PR it names, from the current checkout)")]
    public void TheCommandLine_RunsTheMergeOfThePrItNames()
    {
        var (exit, stdout, stderr) = Invoke("7", "--match-head-commit", Sha, "--match-base-commit", Tip);

        Assert.True(exit == 0, stderr);
        Assert.StartsWith("merged PR #7 (0123456789ab) into feature/x at 111111111111 as 333333333333", stdout);
        Assert.Contains(_s.GitHub.Writes, write => write.Path == Merges);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("--dry-run runs every read and check and merges nothing")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (--dry-run runs every read and check and merges nothing)")]
    public void TheDryRunOption_WritesNothing()
    {
        var (exit, stdout, stderr) = Invoke("7", "--match-head-commit", Sha, "--match-base-commit", Tip, "--dry-run");

        Assert.True(exit == 0, stderr);
        Assert.Equal(["would merge 0123456789ab into feature/x at 111111111111 (PR #7)"], Lines(stdout));
        Assert.Empty(_s.GitHub.Writes);
    }

    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a missing, short or non-hex pin refuses before any network call, the head pin first")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a missing, short or non-hex pin refuses before any network call, the head pin first)")]
    [InlineData(null, Tip, HeadRefusal)]
    [InlineData("0123456", Tip, HeadRefusal)]
    [InlineData("0123456789abcdef0123456789abcdef0123456", Tip, HeadRefusal)]
    [InlineData("0123456789abcdef0123456789abcdef012345678", Tip, HeadRefusal)]
    [InlineData("g123456789abcdef0123456789abcdef01234567", Tip, HeadRefusal)]
    [InlineData(Sha, null, BaseRefusal)]
    [InlineData(Sha, "1111111", BaseRefusal)]
    [InlineData(Sha, "111111111111111111111111111111111111111", BaseRefusal)]
    [InlineData(Sha, "11111111111111111111111111111111111111111", BaseRefusal)]
    [InlineData(Sha, "g111111111111111111111111111111111111111", BaseRefusal)]
    [InlineData(Sha, "feature/x", BaseRefusal)]
    [InlineData(null, null, HeadRefusal)]
    [InlineData("0123456", "feature/x", HeadRefusal)]
    public void AnythingButTwoFullPins_IsRefusedBeforeAnyCall(string? head, string? pin, string refusal)
    {
        var (exit, _, stderr) = Invoke(["7", .. Pins(head, pin)]);

        Assert.Equal(1, exit);
        Assert.StartsWith(refusal, stderr, StringComparison.Ordinal);
        Assert.Single(Lines(stderr));
        Assert.Empty(_s.GitHub.Calls);
    }

    // Upper-case hex is still the full 40-character SHA; it names the same commits.
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("a pin is any full 40-character hex SHA")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (a pin is any full 40-character hex SHA)")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void UpperCasePins_NameTheSameCommits(bool upperHead, bool upperPin)
    {
        const string tip = "abcdef1111111111111111111111111111111111";
        _s.GitHub.On("GET", Branch, Reply(200, BranchAt(tip)));
        _s.GitHub.On("GET", Compare(ReviewBase, tip), Reply(200, """{ "status": "ahead" }"""));
        _s.GitHub.On("GET", Compare(tip, Sha), Reply(200, """{ "status": "diverged" }"""));
        _s.GitHub.On("GET", Compare(Sha, tip), Reply(200, """{ "status": "diverged" }"""));
        _s.GitHub.On("GET", MergeCommit, Reply(200, MergeCommitJson(tip)));

        var (exit, _, stderr) = Invoke("7", "--match-head-commit", upperHead ? Sha.ToUpperInvariant() : Sha,
            "--match-base-commit", upperPin ? tip.ToUpperInvariant() : tip);

        Assert.True(exit == 0, stderr);
        var post = Assert.Single(_s.GitHub.Writes);
        Assert.Equal(Sha, post.Body!["head"]!.GetValue<string>());
    }

    // The released command, with the real gh behind it: no pins refuses before gh is ever started.
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("the shipped command refuses missing pins before any network call")]
    [Trait("Job", "contract: dydo-commands-delivery dydo merge (the shipped command refuses missing pins before any network call)")]
    public void TheShippedCommandWithoutPins_RefusesBeforeGhRuns()
    {
        Environment.CurrentDirectory = _s.Root;

        var (exit, _, stderr) = ConsoleCapture.All(() => MergeCommand.Create().Parse(["7"]).Invoke());

        Assert.Equal(1, exit);
        Assert.StartsWith(HeadRefusal, stderr, StringComparison.Ordinal);
    }
}
