namespace DynaDocs.Tests.Survey;

using System.Globalization;
using System.Text.RegularExpressions;
using DynaDocs.Commands;
using DynaDocs.Tests.Map;
using Dytest.TestTags;
using static DynaDocs.Tests.Map.LinearJson;

public sealed partial class SurveyCommandTests : IDisposable
{
    private readonly LinearCase _case = LinearCase.Start();

    public SurveyCommandTests() => new LinearBoard().Add(1, "started", "Ada").ServeOn(Linear);

    private FakeLinear Linear => _case.Linear;

    private LinearIsolation Env => _case.Env;

    public void Dispose() => _case.Dispose();

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey (a Project UUID, slugId or Linear Project URL names the Project)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey (a Project UUID, slugId or Linear Project URL names the Project)")]
    [InlineData("4e6aa9da-f325-4b53-a318-deba4b1b4d26", "4e6aa9da-f325-4b53-a318-deba4b1b4d26")]
    [InlineData("4E6AA9DA-F325-4B53-A318-DEBA4B1B4D26", "4E6AA9DA-F325-4B53-A318-DEBA4B1B4D26")]
    [InlineData("25acbbb9a90b", "25acbbb9a90b")]
    [InlineData("https://linear.app/x/project/map-25acbbb9a90b", "25acbbb9a90b")]
    [InlineData("https://linear.app/x/project/map-25acbbb9a90b/overview", "25acbbb9a90b")]
    [InlineData("https://linear.app/x/project/25acbbb9a90b/issues", "25acbbb9a90b")]
    public void AProjectReference_IsReadAsThatProject(string argument, string asked)
    {
        var run = SurveyRun.Run(argument);

        Assert.True(run.Code == 0, run.Stderr);
        Assert.Equal(asked, Linear.Calls[0].Var("projectId"));
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey (anything but one Project UUID, slugId or URL is a usage error, exit 2)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey (anything but one Project UUID, slugId or URL is a usage error, exit 2)")]
    [InlineData]
    [InlineData("25acbbb9a90b", "25acbbb9a90c")]
    [InlineData("")]
    [InlineData("P-DYD-46")]
    [InlineData("dydo 3.6.0")]
    [InlineData("25ACBBB9A90B")]
    [InlineData("25acbbb9a90")]
    [InlineData("25acbbb9a90bc")]
    [InlineData("{4e6aa9da-f325-4b53-a318-deba4b1b4d26}")]
    [InlineData("https://example.com/x/project/map-25acbbb9a90b")]
    [InlineData("https://linear.app/x/issue/DYD-530/dydo-survey")]
    [InlineData("https://linear.app/x/team/dyd-25acbbb9a90b")]
    [InlineData("https://linear.app/x/project")]
    [InlineData("https://linear.app/x/project/dydo-current-release")]
    public void AnythingElse_IsAUsageError_BeforeAnyRequest(params string[] arguments)
    {
        var run = SurveyRun.Run(arguments);

        Assert.Equal(2, run.Code);
        Assert.Contains("Project", run.Stderr);
        Assert.Empty(run.Stdout);
        Assert.Empty(Linear.Calls);
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey, DR 063 §1 (no key: dydo map's key help, exit 2, before any request)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey, DR 063 §1 (no key: dydo map's key help, exit 2, before any request)")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task WithoutAKey_ItPrintsDydoMapsKeyHelp_BeforeAnyRequest(string? key)
    {
        Env.Set("LINEAR_API_KEY", key);

        var run = SurveyRun.Run("25acbbb9a90b");
        var (_, _, mapHelp) = await MapRun.Serve(_ => Task.CompletedTask, "--no-browser");

        Assert.Equal(2, run.Code);
        Assert.Contains("Personal API keys", run.Stderr);
        Assert.Equal(mapHelp, run.Stderr);
        Assert.Empty(run.Stdout);
        Assert.Empty(Linear.Calls);
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey (an unknown Project is a usage error, exit 2, naming what Linear lacked)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey (an unknown Project is a usage error, exit 2, naming what Linear lacked)")]
    [InlineData(NoProjectAnswer, "Linear has no project 25acbbb9a90b")]
    [InlineData("""{"errors":[{"message":"Entity not found: Project","extensions":{"type":"invalid input"}}],"data":null}""", "Entity not found: Project")]
    public void AnUnknownProject_IsAUsageError_NamingIt(string answer, string named)
    {
        Linear.Serve(_ => answer);

        var run = SurveyRun.Run("25acbbb9a90b");

        Assert.Equal(2, run.Code);
        Assert.Contains(named, run.Stderr);
        Assert.Empty(run.Stdout);
    }

    [Theory]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey (an API or network failure exits 2 with a message naming it)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey (an API or network failure exits 2 with a message naming it)")]
    [InlineData("HTTP 500", "HTTP 500")]
    [InlineData("a rejected key", "LINEAR_API_KEY")]
    [InlineData("a rate limit", "rate limit")]
    [InlineData("a field missing from the answer", "unexpected response")]
    [InlineData("a null where a value belongs", "unexpected response")]
    [InlineData("no answer", "Could not reach Linear")]
    public void ALinearFailure_Exits2_NamingIt(string failure, string named)
    {
        switch (failure)
        {
            case "HTTP 500": Linear.Fail(500, "{}"); break;
            case "a rejected key": Linear.Fail(400, RejectedKey); break;
            case "a rate limit": Linear.Fail(400, RateLimited); break;
            case "a field missing from the answer": Linear.Serve(_ => """{"data":{"project":{"id":"p"}}}"""); break;
            case "a null where a value belongs":
                Linear.Serve(_ => IssuesPage(Node(Issue(1).Replace("\"title\":\"Issue 1\"", "\"title\":null", StringComparison.Ordinal))));
                break;
            default: Env.Set("DYDO_LINEAR_ENDPOINT", $"http://127.0.0.1:{LoopbackServer.FreePort()}/graphql"); break;
        }

        var run = SurveyRun.Run("25acbbb9a90b");

        Assert.Equal(2, run.Code);
        Assert.Contains(named, run.Stderr);
        Assert.DoesNotContain(FakeLinear.Key, run.Stderr);
        Assert.Empty(run.Stdout);
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey (a Linear that never answers is a network failure: exit 2, named)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey (a Linear that never answers is a network failure: exit 2, named)")]
    public async Task ALinearThatNeverAnswers_Exits2_NamingIt()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Linear.Answer = async _ =>
        {
            await release.Task;
            return (200, NoProjectAnswer);
        };
        var pending = Task.Run(() => SurveyRun.Run("25acbbb9a90b"));
        try
        {
            var run = await pending.WaitAsync(TimeSpan.FromSeconds(140));

            Assert.Equal(2, run.Code);
            Assert.Contains("did not answer in time", run.Stderr);
            Assert.Empty(run.Stdout);
        }
        finally
        {
            release.TrySetResult();
            await pending.WaitAsync(TimeSpan.FromSeconds(10));
        }
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("DR 063 §5 (a ticket that vanishes mid-read is named as that ticket, not as an unknown Project)")]
    [Trait("Job", "contract: DR 063 §5 (a ticket that vanishes mid-read is named as that ticket, not as an unknown Project)")]
    public void ATicketGoneMidRead_IsNamed_NotCalledAnUnknownProject()
    {
        Linear.Serve(call => call.Operation switch
        {
            "ProjectIssues" => IssuesPage(Node(Issue(1), inverseRelations: Connection("", more: true, cursor: "c1"))),
            "IssueIncomingPage" => """{"data":{"issue":null}}""",
            _ => throw new InvalidOperationException(call.Operation),
        });

        var run = SurveyRun.Run("25acbbb9a90b");

        Assert.Equal(2, run.Code);
        Assert.Contains("ticket id-1", run.Stderr);
        Assert.DoesNotContain("no project", run.Stderr);
        Assert.Empty(run.Stdout);
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey (exit 0; the first line names the Project, the UTC time and the count; one line per finding)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey (exit 0; the first line names the Project, the UTC time and the count; one line per finding)")]
    public void ARead_Exits0_WithAHeader_AndOneLinePerFinding()
    {
        new LinearBoard().Add(1).Add(2, "backlog").Add(3, "started", "Ada").ServeOn(Linear);
        var before = DateTime.UtcNow.AddSeconds(-1);

        var run = SurveyRun.Run("25acbbb9a90b");

        Assert.True(run.Code == 0, run.Stderr);
        Assert.Empty(run.Stderr);
        var header = Header().Match(run.Lines[0]);
        Assert.True(header.Success, run.Lines[0]);
        var time = DateTime.ParseExact(header.Groups[1].Value, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
        Assert.InRange(time, before, DateTime.UtcNow.AddSeconds(1));
        Assert.Equal(run.Lines.Length - 1, int.Parse(header.Groups[2].Value, CultureInfo.InvariantCulture));
        Assert.All(run.Lines.Skip(1), line => Assert.Matches(FindingLine(), line));
        Assert.Equal(["pickable DYD-1", "uncontracted DYD-2"], run.Keys);
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey (a successful read exits 0 with no findings too)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey (a successful read exits 0 with no findings too)")]
    public void AQuietProject_Exits0_WithZeroFindings()
    {
        new LinearBoard().Add(1, "started").Add(2, "completed").ServeOn(Linear);

        var run = SurveyRun.Run("25acbbb9a90b");

        Assert.True(run.Code == 0, run.Stderr);
        Assert.Matches(@"^dydo survey Map \S+: 0 findings$", Assert.Single(run.Lines));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Contract("dydo-commands-linear.md dydo survey, DR 063 §1 §2 (reads once with the user's key; writes nothing, keeps nothing)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo survey, DR 063 §1 §2 (reads once with the user's key; writes nothing, keeps nothing)")]
    public void ASurvey_OnlyReads_Once_AndWritesNothing()
    {
        var before = Env.Listing();

        var run = SurveyRun.Run("25acbbb9a90b");

        Assert.Equal(0, run.Code);
        Assert.Equal(["ProjectIssues", "FreeLinkedIssues"], Linear.Calls.Select(call => call.Operation));
        Assert.All(Linear.Calls, call =>
        {
            Assert.Equal(FakeLinear.Key, call.Authorization);
            Assert.StartsWith("query ", call.Query.TrimStart(), StringComparison.Ordinal);
            Assert.DoesNotContain("mutation", call.Query, StringComparison.Ordinal);
        });
        Assert.Equal(before, Env.Listing());
        Assert.False(Directory.Exists(Env.Cache));
    }

    [Fact]
    [Feature("dydo.survey"), EndToEndTest, Trap("a run cancelled by Ctrl+C printed a digest as though Linear had answered")]
    [Trait("Job", "trap: DYD-530 a run cancelled by Ctrl+C printed a digest as though Linear had answered")]
    public async Task ACancelledRun_PrintsNoDigest()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        var (_, stdout, stderr) = await ConsoleCapture.AllAsync(async () =>
        {
            try
            {
                return await CliParsing.Parse(DydoRootCommand.Create(), ["survey", "25acbbb9a90b"])
                    .InvokeAsync(cancellationToken: cancelled.Token);
            }
            catch (OperationCanceledException)
            {
                return -1;
            }
        });

        Assert.DoesNotContain("findings", stdout);
        Assert.DoesNotContain("Linear did not answer", stderr);
    }

    [GeneratedRegex(@"^dydo survey Map (\d{4}-\d\d-\d\dT\d\d:\d\d:\d\dZ): (\d+) findings$")]
    private static partial Regex Header();

    [GeneratedRegex(@"^[a-z-]+ (-|[A-Z][A-Z0-9]*-\d+) .+ — .+$")]
    private static partial Regex FindingLine();
}
