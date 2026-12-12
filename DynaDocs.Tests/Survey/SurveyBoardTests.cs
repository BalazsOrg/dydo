namespace DynaDocs.Tests.Survey;

using DynaDocs.Tests.Map;
using static DynaDocs.Tests.Map.LinearJson;

[Collection("Integration")]
public sealed class SurveyBoardTests : IDisposable
{
    private const string Started = """{"name":"In Progress","type":"started","color":"#fff"}""";
    private const string Done = """{"name":"Done","type":"completed","color":"#fff"}""";
    private const string Project = "25acbbb9a90b";
    private readonly FakeLinear _linear = new();
    private readonly FakeLinearServer _server;
    private readonly string? _key = Environment.GetEnvironmentVariable("LINEAR_API_KEY");
    private readonly string? _endpoint = Environment.GetEnvironmentVariable("DYDO_LINEAR_ENDPOINT");
    private readonly string? _cache = Environment.GetEnvironmentVariable("DYDO_MAP_CACHE_DIR");
    private readonly string _scratch = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());

    public SurveyBoardTests()
    {
        _server = new FakeLinearServer(_linear);
        Environment.SetEnvironmentVariable("LINEAR_API_KEY", FakeLinear.ApiKey);
        Environment.SetEnvironmentVariable("DYDO_LINEAR_ENDPOINT", _server.Endpoint.ToString());
        Environment.SetEnvironmentVariable("DYDO_MAP_CACHE_DIR", _scratch);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("LINEAR_API_KEY", _key);
        Environment.SetEnvironmentVariable("DYDO_LINEAR_ENDPOINT", _endpoint);
        Environment.SetEnvironmentVariable("DYDO_MAP_CACHE_DIR", _cache);
        _server.Dispose();
        _linear.Dispose();
    }

    [Fact]
    [Trait("Job", "contract: dydo 4.0.0 S22 S26 H7, DR 070 §9 §13, DYD-1621")]
    public void BoardGroupsOpenWorkAndReadsItAfreshWithoutWriting()
    {
        var work = Issue("1", Started, assignee: """{"name":"Assignee"}""", labels: Labels("Feature:red", "HITL:blue"));
        var part = Issue("2", Started, parent: """{"id":"1","identifier":"DYD-1"}""", labels: Labels("Bug:red", "blocker:red"));
        var should = Issue("3", parent: """{"id":"8","identifier":"DYD-8"}""", labels: Labels("Bug:red", "should:orange"));
        var nit = Issue("4", labels: Labels("nit:grey"));
        var holder = """{"title":"T3 · writer · model","url":"t3-thread://local/current","createdAt":"2026-02-02T00:00:00Z"}""";
        var previous = """{"title":"T3 · writer · model","url":"t3-thread://local/old","createdAt":"2026-02-01T00:00:00Z"}""";
        var pr = """{"title":"Change","url":"https://github.com/example/sample/pull/42","createdAt":"2026-02-03T00:00:00Z"}""";
        var sevenDaysAgo = DateTimeOffset.UtcNow.AddDays(-7).AddHours(-1).ToString("O");
        _linear.Serve(_ => IssuesPage(string.Join(",",
            Node(Details(nit)), Node(Details(should, sevenDaysAgo)), Node(Details(part)),
            Node(Details(work, attachments: $"{previous},{pr},{holder}"),
                relations: Connection(Outgoing("r1", "blocks", nit))),
            Node(Details(Issue("8", Done, labels: Labels("should:red")))))));

        var board = Board();
        Assert.Contains("DYD-1 Issue 1", board);
        Assert.Contains("Feature", board);
        Assert.Contains("In Progress", board);
        Assert.Contains("now: DYD-2 Issue 2", board);
        Assert.Contains("HITL", board);
        Assert.Contains("t3-thread://local/current", board);
        Assert.DoesNotContain("Assignee", board);
        Assert.DoesNotContain("local/old", board);
        Assert.Contains("https://github.com/example/sample/pull/42", board);
        Assert.Contains("unverified", board);
        Assert.Contains("should DYD-3 7d", board);
        Assert.Contains("nit DYD-4", board);
        Assert.DoesNotContain("Issue 8", board);
        Assert.Matches(@"(?s)Group DYD-1\b(?:(?!Group ).)*DYD-2 Issue 2(?:(?!Group ).)*DYD-4 Issue 4", board);
        Assert.Contains("Group DYD-3", board);

        _linear.Serve(_ => IssuesPage(""));
        Assert.DoesNotContain("DYD-1", Board());
        Assert.Equal(2, _linear.Calls.Count);
        Assert.All(_linear.Calls, call =>
        {
            Assert.StartsWith("query ", call.Query.TrimStart(), StringComparison.Ordinal);
            Assert.DoesNotContain("mutation", call.Query, StringComparison.Ordinal);
            Assert.Contains("createdAt", call.Query);
            Assert.Contains("comments(", call.Query);
            Assert.Contains("attachments(", call.Query);
            Assert.Equal(Project, call.Var("projectId"));
        });
        Assert.False(Path.Exists(_scratch), $"Survey wrote to the map cache at {_scratch}");
    }

    [Fact]
    [Trait("Job", "contract: dydo 4.0.0 R17 and DYD-1621 sibling Review rounds")]
    public void LatestVerdictBelongsOnlyToTheReviewedSibling()
    {
        var work = Issue("1", Started, labels: Labels("Feature:red"));
        var other = Issue("10", Started, labels: Labels("Feature:red"));
        var newer = Issue("7", Done, labels: Labels("Review:blue")).Replace("Issue 7", "Review r2: DYD-1", StringComparison.Ordinal);
        var older = Issue("9", Done, labels: Labels("Review:blue"));
        var active = Issue("11", Started, labels: Labels("Review:blue"));
        _linear.Serve(_ => IssuesPage(string.Join(",",
            Node(Details(newer, "2026-02-03T00:00:00Z", comments: Comment("**FAIL** — blockers")),
                relations: Connection(Outgoing("a", "related", work) + "," + Outgoing("b", "related", other))),
            Node(Details(older, comments: Comment("PASS - rubric/type: code")),
                inverseRelations: Connection(Incoming("c", "related", work))),
            Node(Details(active, "2026-02-05T00:00:00Z", comments: Comment("t3-thread://local/reviewer")),
                inverseRelations: Connection(Incoming("d", "related", work))),
            Node(Details(other)), Node(Details(work, comments: Comment("PASS"))))));

        var board = Board();
        Assert.Matches(@"DYD-1 Issue 1[^\n]*FAIL DYD-7", board);
        Assert.Contains("now: DYD-11 Issue 11", board);
        Assert.Contains("t3-thread://local/reviewer", board);
        Assert.DoesNotMatch(@"DYD-10 Issue 10[^\n]*FAIL", board);
        Assert.DoesNotContain("PASS", board);
        Assert.DoesNotContain("Issue 9", board);
    }

    [Fact]
    [Trait("Job", "contract: dydo 4.0.0 R17 S13 S26, DR 063 §2")]
    public void VerdictOnALaterPageIsReadOnceAndAnIncompleteReadPrintsNoBoard()
    {
        var work = Issue("1", Started);
        var review = Issue("2", Done, labels: Labels("Review:red"));
        var comments = Connection(Comment("See the previous PASS"), more: true, cursor: "more");
        var details = Details(review).Replace($"\"comments\":{Connection("")}", $"\"comments\":{comments}", StringComparison.Ordinal);
        var page = IssuesPage(Node(details, inverseRelations: Connection(Incoming("r", "related", work))));
        var verdicts = Connection(Comment("PASS - rubric/type: code"));
        var answer = $$"""{"data":{"issue":{"comments":{{verdicts}} } } }""";
        _linear.Serve(call => call.Var("after") switch
        {
            "more" => answer,
            "reviews" => page,
            _ => IssuesPage(Node(Details(work)), more: true, cursor: "reviews"),
        });

        var board = Board();
        Assert.Matches(@"DYD-1 Issue 1[^\n]*PASS DYD-2", board);
        Assert.Equal(3, _linear.Calls.Count);
        answer = """{"data":{"issue":null}}""";
        var (code, stdout, stderr) = DydoCli.Run("survey", "board", Project);
        Assert.Equal(2, code);
        Assert.Empty(stdout);
        Assert.Contains("ticket 2", stderr);
    }

    private static string Board()
    {
        var (code, stdout, stderr) = DydoCli.Run("survey", "board", Project);
        Assert.True(code == 0, $"exit {code}, expected 0. {stderr}{stdout}");
        Assert.Empty(stderr);
        Assert.StartsWith("dydo survey board Map ", stdout, StringComparison.Ordinal);
        return stdout;
    }

    private static string Details(string issue, string created = "2026-02-01T00:00:00Z", string attachments = "", string comments = "") =>
        $$"""{{issue}},"createdAt":"{{created}}","attachments":{{Connection(attachments)}},"comments":{{Connection(comments)}}""";

    private static string Comment(string body) => $$"""{"body":"{{body}}","createdAt":"2026-02-04T00:00:00Z"}""";
}
