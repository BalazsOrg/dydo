namespace DynaDocs.Tests.Survey;

using DynaDocs.Tests.Map;
using static DynaDocs.Tests.Map.LinearJson;

[Collection("Integration")]
public sealed partial class SurveyBoardTests : IDisposable
{
    private const string Started = """{"name":"In Progress","type":"started","color":"#fff"}""";
    private const string Done = """{"name":"Done","type":"completed","color":"#fff"}""";
    private const string Project = "25acbbb9a90b";
    private const string Reviewer = """{"title":"T3 · reviewer · model","url":"t3-thread://local/reviewer","createdAt":"2026-02-03T12:00:00Z"}""";
    private const string Signature = "[T3 · reviewer · model](t3-thread://local/reviewer)";
    private const string Pass = "PASS - rubric/type: code; candidate aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa; base bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string Failure = "**FAIL** — Ticket review\nBlocker: missing input.";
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
        var part = Issue("2", Started, parent: Parent("1", Labels("Feature:red", "HITL:blue")), labels: Labels("Bug:red", "blocker:red"));
        var should = Issue("3", parent: Parent("8", Labels("should:red")), labels: Labels("Bug:red", "should:orange"));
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
        var newer = Review("7").Replace("Issue 7", "Review r2: DYD-1", StringComparison.Ordinal);
        var older = Review("9");
        var active = Issue("11", Started, labels: Labels("Review:blue"));
        _linear.Serve(_ => IssuesPage(string.Join(",",
            Node(Details(newer, "2026-02-03T00:00:00Z", Reviewer, Comment($"{Failure}\n{Signature}")),
                relations: Connection(Outgoing("a", "related", work) + "," + Outgoing("b", "related", other))),
            Node(Details(older, attachments: Reviewer, comments: SignedPass()),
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
        var review = Review("2");
        var comments = Connection(Comment("See the previous PASS"), more: true, cursor: "more");
        var details = Details(review, attachments: Reviewer).Replace($"\"comments\":{Connection("")}", $"\"comments\":{comments}", StringComparison.Ordinal);
        var page = IssuesPage(Node(details, inverseRelations: Connection(Incoming("r", "related", work))));
        var verdicts = Connection(SignedPass());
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

    [Theory]
    [Trait("Job", "trap: DYD-2557 filtering work before resolving Review links misattributes verdicts or revives an older PASS")]
    [InlineData("closed")]
    [InlineData("external")]
    [InlineData("open")]
    public void AmbiguousRoundCannotGiveASiblingAVerdictOrLeaveAnOlderPassCurrent(string endpoint)
    {
        var work = Issue("1", Started);
        var second = endpoint switch
        {
            "closed" => Issue("2", Done),
            "external" => Issue("2", Started, project: InOther),
            _ => Issue("2", Started),
        };
        var older = Node(Details(Review("4"), attachments: Reviewer, comments: SignedPass()),
            relations: Connection(Outgoing("a", "related", work)));
        var newer = Node(Details(Review("5"), "2026-02-03T00:00:00Z", Reviewer, Comment($"{Failure}\n{Signature}")),
            relations: Connection(Outgoing("b", "related", work) + "," + Outgoing("c", "related", second)));
        var sibling = endpoint == "open" ? "," + Node(Details(second)) : "";
        _linear.Serve(_ => IssuesPage(string.Join(",", Node(Details(work)), older, newer) + sibling));

        var board = Board();
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: unknown", board);
        Assert.DoesNotContain("FAIL", board);
        Assert.DoesNotContain("PASS", board);
    }

    [Fact]
    [Trait("Job", "trap: DYD-2557 later discussion overwrote a root verdict below a heading")]
    public void LaterDiscussionCannotReplaceTheRootVerdict()
    {
        var verdict = Comment($"## Round findings\n\n{Failure}\n{Signature}");
        var discussion = Comment("PASS would require another round", "2026-02-05T00:00:00Z");
        var reply = SignedPass().Replace("\"parent\":null", "\"parent\":{\"id\":\"earlier\"}", StringComparison.Ordinal);
        ServeReview($"{discussion},{verdict},{reply}");
        Assert.Matches(@"DYD-1 Issue 1[^\n]*FAIL DYD-2", Board());
    }

    [Fact]
    [Trait("Job", "contract: R17 and FR31, a round has one root verdict")]
    public void ConflictingRootRecordsAreUnknown()
    {
        ServeReview(SignedPass() + "," + Comment($"{Failure}\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: unknown DYD-2", Board());
    }

    [Fact]
    [Trait("Job", "contract: R17 and Review resource, a scoped PASS names both full commits")]
    public void ScopedPassUnderAHeading()
    {
        ServeReview(Comment($"## Review\nScope: Ticket review\n\n{Pass}\n{Signature}"));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: PASS DYD-2", Board());
    }

    [Theory]
    [Trait("Job", "contract: R17, FR26 and FR31, only the root captain gives a verdict")]
    [InlineData(Pass + "\nTicket review")]
    [InlineData(Failure + "\n[T3 · reviewer · model](t3-thread://local/seat)")]
    [InlineData("PASS would require another round\nTicket review\n" + Signature)]
    public void UnattributedStatementsAndDiscussionAreUnknown(string body)
    {
        ServeReview(Comment(body));
        Assert.Matches(@"DYD-1 Issue 1[^\n]*review: unknown DYD-2", Board());
    }

    [Fact]
    [Trait("Job", "trap: DYD-2557 a should beyond the first ten labels disappears from the board")]
    public void BoardReadsOverflowLabels()
    {
        var ten = string.Join(",", Enumerable.Range(1, 10).Select(n => $$"""{"name":"tag{{n}}","color":"red"}"""));
        var issue = Issue("1", labels: Connection(ten, more: true, cursor: "labels"));
        var rest = Connection("""{"name":"should","color":"orange"}""");
        _linear.Serve(call => call.Var("after") == "labels"
            ? $$"""{"data":{"issue":{"labels":{{rest}} } } }"""
            : IssuesPage(Node(Details(issue))));
        Assert.Contains("should DYD-1", Board());
        Assert.Equal(2, _linear.Calls.Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("stuck")]
    [Trait("Job", "trap: DYD-2557 a missing or repeated continuation cursor causes repeated requests")]
    public void BrokenCommentContinuationFailsBeforeRepeatingTheRequest(string? cursor)
    {
        var comments = Connection("", more: true, cursor: cursor);
        var details = Details(Issue("1")).Replace($"\"comments\":{Connection("")}", $"\"comments\":{comments}", StringComparison.Ordinal);
        _linear.Serve(_ => _linear.Calls.Count switch
        {
            1 => IssuesPage(Node(details)),
            2 => $$"""{"data":{"issue":{"comments":{{comments}} } } }""",
            _ => """{"data":{"issue":null}}""",
        });

        var (code, stdout, stderr) = DydoCli.Run("survey", "board", Project);
        Assert.Equal(2, code);
        Assert.Empty(stdout);
        Assert.Contains("cursor", stderr);
        Assert.Equal(cursor is null ? 1 : 2, _linear.Calls.Count);
    }

    private void ServeReview(string comments)
    {
        var work = Issue("1", Started);
        _linear.Serve(_ => IssuesPage(Node(Details(work)) + "," +
            Node(Details(Review("2"), attachments: Reviewer, comments: comments),
                relations: Connection(Outgoing("r", "related", work)))));
    }

    private static string Issue(string id, string? state = null, string project = InMap,
        string assignee = "null", string parent = "null", string? labels = null) =>
        state is null
            ? LinearJson.Issue(id, project: project, assignee: assignee, parent: parent, labels: labels ?? Connection(""))
            : LinearJson.Issue(id, state, project, assignee, parent, labels: labels ?? Connection(""));

    private static string Labels(params string[] labels) =>
        Connection(string.Join(",", labels.Select(label => label.Split(':'))
            .Select(pair => $$"""{"name":"{{pair[0]}}","color":"{{pair[1]}}"}""")));

    private static string Parent(string id, string labels) =>
        $$"""{"id":"{{id}}","identifier":"DYD-{{id}}","labels":{{labels}} }""";

    private static string Review(string id) => Issue(id, Done, labels: Labels("Review:red", "Ticket review:blue"));

    private static string SignedPass() => Comment($"{Pass}\nTicket review\n{Signature}");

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

    private static string Comment(string body, string created = "2026-02-04T00:00:00Z") =>
        $$"""{"body":{{System.Text.Json.JsonSerializer.Serialize(body)}},"createdAt":"{{created}}","parent":null}""";
}
