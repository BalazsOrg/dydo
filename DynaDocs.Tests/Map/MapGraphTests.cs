namespace DynaDocs.Tests.Map;

using System.Net;
using System.Text.Json;
using static LinearJson;

/// <summary>
/// What <c>GET /api/graph</c> answers for one Project: every issue across Linear's pages, the far ends
/// outside it, and only <c>blocks</c> and <c>related</c> relations, with archived issues and every
/// relation touching one excluded and resolved blockers kept (DR 052 §1 §5; plan API contract, b995a19).
/// </summary>
public sealed class MapGraphTests : IDisposable
{
    private readonly LinearCase _case = LinearCase.Start();

    private FakeLinear Linear => _case.Linear;

    public void Dispose() => _case.Dispose();

    private async Task<JsonElement> Graph()
    {
        Answer? answer = null;
        await MapRun.Serve(async browser => answer = await browser.Graph(), "--no-browser");
        Assert.True(answer!.Status == HttpStatusCode.OK, answer.Body);
        return answer.Json;
    }

    private static List<string> Ids(JsonElement graph, string list) =>
        [.. graph.GetProperty(list).EnumerateArray().Select(issue => issue.GetProperty("id").GetString()!).Order()];

    private static List<string> Relations(JsonElement graph) =>
        [.. graph.GetProperty("relations").EnumerateArray()
            .Select(r => $"{r.GetProperty("id")} {r.GetProperty("type")} {r.GetProperty("from")}>{r.GetProperty("to")}").Order()];

    [Fact]
    [Trait("Job", "contract: DR 052 §1 (the whole Project: every issue across Linear's pages)")]
    public async Task EveryIssue_IsRead_AcrossPages()
    {
        static string Page(int from, int count) => string.Join(",", Enumerable.Range(from, count).Select(n => Node(Issue(n))));
        Linear.Serve(call => call.Var("after") switch
        {
            null => IssuesPage(Page(1, 20), more: true, cursor: "c1"),
            "c1" => IssuesPage(Page(21, 20), more: true, cursor: "c2"),
            _ => IssuesPage(Page(41, 3)),
        });

        var graph = await Graph();

        Assert.Equal(Enumerable.Range(1, 43).Select(n => $"id-{n}").Order(), Ids(graph, "issues"));
        Assert.All(Linear.Calls, call => Assert.Equal(ProjectId, call.Var("projectId")));
    }

    [Fact]
    [Trait("Job", "contract: plan API contract (b995a19) Graph project and Issue fields: state with colour, assignee, parent, team, project, labels with colour")]
    public async Task EachIssue_CarriesItsFields()
    {
        Linear.Serve(_ => IssuesPage(string.Join(",",
            Node(Issue(1, assignee: "Ada", labels: Labels("Feature"))),
            Node(Issue(2, "duplicate", parent: """{"id":"id-1","identifier":"DYD-1"}""", labels: "null")))));

        var graph = await Graph();
        var project = graph.GetProperty("project");
        Assert.Equal((ProjectId, "Map", "https://linear.app/x/project/map-25acbbb9a90b"),
            (project.GetProperty("id").GetString(), project.GetProperty("name").GetString(), project.GetProperty("url").GetString()));
        var issues = graph.GetProperty("issues").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetString()!);

        var one = issues["id-1"];
        Assert.Equal(("DYD-1", "Issue 1", "https://linear.app/x/issue/DYD-1"),
            (one.GetProperty("identifier").GetString(), one.GetProperty("title").GetString(), one.GetProperty("url").GetString()));
        var state = one.GetProperty("state");
        Assert.Equal(("Todo", "unstarted", "#5e6ad2"),
            (state.GetProperty("name").GetString(), state.GetProperty("type").GetString(), state.GetProperty("color").GetString()));
        Assert.Equal("Ada", one.GetProperty("assignee").GetString());
        Assert.Equal(("t-dyd", "DYD"), (one.GetProperty("team").GetProperty("id").GetString(), one.GetProperty("team").GetProperty("key").GetString()));
        Assert.Equal((ProjectId, "Map"),
            (one.GetProperty("project").GetProperty("id").GetString(), one.GetProperty("project").GetProperty("name").GetString()));
        var label = Assert.Single(one.GetProperty("labels").EnumerateArray());
        Assert.Equal(("Feature", "#BB87FC"), (label.GetProperty("name").GetString(), label.GetProperty("color").GetString()));
        var two = issues["id-2"];
        Assert.Equal(("duplicate", "id-1"), (two.GetProperty("state").GetProperty("type").GetString(), two.GetProperty("parentId").GetString()));
        Assert.Equal(JsonValueKind.Null, two.GetProperty("assignee").ValueKind);
        Assert.Equal(0, two.GetProperty("labels").GetArrayLength());
    }

    [Fact]
    [Trait("Job", "contract: plan API contract (b995a19) only blocks and related are kept, once each; duplicate and similar are dropped")]
    public async Task OnlyBlocksAndRelated_AreKept_OnceEach()
    {
        Linear.Serve(_ => IssuesPage(string.Join(",",
            Node(Issue(1), relations: Connection(string.Join(",",
                Outgoing("r-blocks", "blocks", Issue(2)), Outgoing("r-related", "related", Issue(2)),
                Outgoing("r-dup", "duplicate", Issue(2)), Outgoing("r-sim", "similar", Issue(2))))),
            Node(Issue(2), inverseRelations: Connection(string.Join(",",
                Incoming("r-blocks", "blocks", Issue(1)), Incoming("r-related", "related", Issue(1))))))));

        var graph = await Graph();

        Assert.Equal(["r-blocks blocks id-1>id-2", "r-related related id-1>id-2"], Relations(graph));
        Assert.Empty(Ids(graph, "external"));
    }

    [Fact]
    [Trait("Job", "contract: DR 052 §5 (a far end outside the Project is external, with its Project or none)")]
    public async Task FarEndsOutsideTheProject_AreExternal_WithTheirProjectOrNone()
    {
        Linear.Serve(_ => IssuesPage(Node(Issue(1),
            relations: Connection(Outgoing("r-out", "related", Issue(9, project: InOther))),
            inverseRelations: Connection(string.Join(",",
                Incoming("r-none", "blocks", Issue(8, project: NoProject)),
                Incoming("r-other", "blocks", Issue(9, project: InOther)))))));

        var graph = await Graph();

        Assert.Equal(["id-1"], Ids(graph, "issues"));
        Assert.Equal(["id-8", "id-9"], Ids(graph, "external"));
        var external = graph.GetProperty("external").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetString()!);
        Assert.Equal(JsonValueKind.Null, external["id-8"].GetProperty("project").ValueKind);
        Assert.Equal("p-other", external["id-9"].GetProperty("project").GetProperty("id").GetString());
        Assert.Equal(["r-none blocks id-8>id-1", "r-other blocks id-9>id-1", "r-out related id-1>id-9"], Relations(graph));
    }

    [Theory]
    [Trait("Job", "contract: DR 052 §5 (archived issues are excluded with every relation touching one)")]
    [InlineData("member")]
    [InlineData("outgoing far end")]
    [InlineData("incoming far end")]
    public async Task AnArchivedIssue_IsExcluded_WithEveryRelationTouchingIt(string where)
    {
        Linear.Serve(_ => IssuesPage(where switch
        {
            "member" => string.Join(",",
                Node(Issue(1), inverseRelations: Connection(Incoming("r1", "blocks", Archived(Issue(3))))),
                Node(Archived(Issue(3)), relations: Connection(Outgoing("r1", "blocks", Issue(1))))),
            "outgoing far end" => Node(Issue(1),
                relations: Connection(Outgoing("r1", "blocks", Archived(Issue(9, project: InOther))))),
            _ => Node(Issue(1),
                inverseRelations: Connection(Incoming("r1", "related", Archived(Issue(9, project: NoProject))))),
        }));

        var graph = await Graph();

        Assert.Equal(["id-1"], Ids(graph, "issues"));
        Assert.Empty(Ids(graph, "external"));
        Assert.Empty(Relations(graph));
    }

    [Theory]
    [Trait("Job", "contract: DR 052 §5 (a resolved blocker keeps its blocks relation)")]
    [InlineData("completed")]
    [InlineData("canceled")]
    [InlineData("duplicate")]
    public async Task AResolvedBlocker_KeepsItsBlocksRelation(string type)
    {
        Linear.Serve(_ => IssuesPage(string.Join(",",
            Node(Issue(1), inverseRelations: Connection(Incoming("r1", "blocks", Issue(2, type)))),
            Node(Issue(2, type), relations: Connection(Outgoing("r1", "blocks", Issue(1)))))));

        Assert.Equal(["r1 blocks id-2>id-1"], Relations(await Graph()));
    }

    [Fact]
    [Trait("Job", "trap: DYD-264 an issue with more than ten relations each way overflows into further pages, read until both lists end")]
    public async Task RelationsPastTheFirstPage_AreReadUntilBothListsEnd()
    {
        // Linear's first page holds ten each way: 13 outgoing and 13 incoming relations overflow both lists.
        static string Out(int from, int to, string project = InOther) =>
            string.Join(",", Enumerable.Range(from, to - from + 1).Select(n => Outgoing($"r-o{n}", "blocks", Issue(n, project: project))));
        static string In(int from, int to, string project = InOther) =>
            string.Join(",", Enumerable.Range(from, to - from + 1).Select(n => Incoming($"r-i{n}", "related", Issue(n, project: project))));
        Linear.Serve(call => (call.Operation, call.Var("after"), call.Var("invAfter")) switch
        {
            ("ProjectIssues", _, _) => IssuesPage(Node(Issue(1),
                relations: Connection(Out(101, 110), more: true, cursor: "out1"),
                inverseRelations: Connection(In(201, 210), more: true, cursor: "in1"))),
            ("IssueRelationsPage", "out1", "in1") => RelationsPage(
                Connection(Out(111, 113), cursor: "out2"),
                Connection(In(211, 212), more: true, cursor: "in2")),
            // A finished list keeps its last cursor and answers an empty page.
            ("IssueRelationsPage", "out2", "in2") => RelationsPage(
                Connection("", cursor: "out2"),
                Connection(In(213, 213, NoProject), cursor: "in3")),
            _ => throw new InvalidOperationException($"unexpected {call.Operation} {call.Var("after")} {call.Var("invAfter")}"),
        });

        var graph = await Graph();

        var expected = Enumerable.Range(101, 13).Select(n => $"r-o{n}").Concat(Enumerable.Range(201, 13).Select(n => $"r-i{n}"));
        Assert.Equal(expected.Order(), graph.GetProperty("relations").EnumerateArray().Select(r => r.GetProperty("id").GetString()!).Order());
        Assert.Equal(Enumerable.Range(101, 13).Concat(Enumerable.Range(201, 13)).Select(n => $"id-{n}").Order(), Ids(graph, "external"));
        Assert.Equal(2, Linear.CallsTo("IssueRelationsPage"));
        Assert.All(Linear.Calls.Where(call => call.Operation == "IssueRelationsPage"), call => Assert.Equal("id-1", call.Var("id")));
    }

    [Fact]
    [Trait("Job", "contract: plan API contract (b995a19) not_found 404 when an issue whose relations overflow is gone mid-read")]
    public async Task AnOverflowingIssueGoneMidRead_IsNotFound()
    {
        Linear.Serve(call => call.Operation == "ProjectIssues"
            ? IssuesPage(Node(Issue(1), relations: Connection("", more: true, cursor: "c")))
            : """{"data":{"issue":null}}""");
        Answer? answer = null;

        await MapRun.Serve(async browser => answer = await browser.Graph(), "--no-browser");

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (answer!.Status, answer.ErrorCode));
    }
}
