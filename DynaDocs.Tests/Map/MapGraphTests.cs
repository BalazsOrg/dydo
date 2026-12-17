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
    private readonly FakeLinear _linear = new();
    private readonly LinearIsolation _env;

    public MapGraphTests() => _env = new LinearIsolation(_linear.Endpoint);

    public void Dispose()
    {
        _env.Dispose();
        _linear.Dispose();
    }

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
        _linear.Serve(call => call.Var("after") switch
        {
            null => IssuesPage(Page(1, 20), more: true, cursor: "c1"),
            "c1" => IssuesPage(Page(21, 20), more: true, cursor: "c2"),
            _ => IssuesPage(Page(41, 3)),
        });

        var graph = await Graph();

        Assert.Equal(Enumerable.Range(1, 43).Select(n => $"id-{n}").Order(), Ids(graph, "issues"));
        Assert.All(_linear.Calls, call => Assert.Equal(ProjectId, call.Var("projectId")));
    }

    [Fact]
    [Trait("Job", "contract: plan API contract (b995a19) Issue fields: state, assignee, parent, team, project, labels")]
    public async Task EachIssue_CarriesItsFields()
    {
        _linear.Serve(_ => IssuesPage(string.Join(",",
            Node(Issue(1, assignee: "Ada", labels: Labels("Feature"))),
            Node(Issue(2, "duplicate", parent: """{"id":"id-1","identifier":"DYD-1"}""", labels: "null")))));

        var issues = (await Graph()).GetProperty("issues").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetString()!);

        var one = issues["id-1"];
        Assert.Equal(("DYD-1", "Issue 1", "https://linear.app/x/issue/DYD-1"),
            (one.GetProperty("identifier").GetString(), one.GetProperty("title").GetString(), one.GetProperty("url").GetString()));
        Assert.Equal(("Todo", "unstarted"),
            (one.GetProperty("state").GetProperty("name").GetString(), one.GetProperty("state").GetProperty("type").GetString()));
        Assert.Equal("Ada", one.GetProperty("assignee").GetString());
        Assert.Equal(("t-dyd", "DYD"), (one.GetProperty("team").GetProperty("id").GetString(), one.GetProperty("team").GetProperty("key").GetString()));
        Assert.Equal(ProjectId, one.GetProperty("project").GetProperty("id").GetString());
        Assert.Equal("Feature", one.GetProperty("labels")[0].GetProperty("name").GetString());
        var two = issues["id-2"];
        Assert.Equal(("duplicate", "id-1"), (two.GetProperty("state").GetProperty("type").GetString(), two.GetProperty("parentId").GetString()));
        Assert.Equal(JsonValueKind.Null, two.GetProperty("assignee").ValueKind);
        Assert.Equal(0, two.GetProperty("labels").GetArrayLength());
    }

    [Fact]
    [Trait("Job", "contract: plan API contract (b995a19) only blocks and related are kept, once each; duplicate and similar are dropped")]
    public async Task OnlyBlocksAndRelated_AreKept_OnceEach()
    {
        _linear.Serve(_ => IssuesPage(string.Join(",",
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
        _linear.Serve(_ => IssuesPage(Node(Issue(1),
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
        _linear.Serve(_ => IssuesPage(where switch
        {
            "member" => string.Join(",",
                Node(Issue(1), inverseRelations: Connection(Incoming("r1", "blocks", Issue(3, archivedAt: Archived)))),
                Node(Issue(3, archivedAt: Archived), relations: Connection(Outgoing("r1", "blocks", Issue(1))))),
            "outgoing far end" => Node(Issue(1),
                relations: Connection(Outgoing("r1", "blocks", Issue(9, project: InOther, archivedAt: Archived)))),
            _ => Node(Issue(1),
                inverseRelations: Connection(Incoming("r1", "related", Issue(9, project: NoProject, archivedAt: Archived)))),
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
        _linear.Serve(_ => IssuesPage(string.Join(",",
            Node(Issue(1), inverseRelations: Connection(Incoming("r1", "blocks", Issue(2, type)))),
            Node(Issue(2, type), relations: Connection(Outgoing("r1", "blocks", Issue(1)))))));

        Assert.Equal(["r1 blocks id-2>id-1"], Relations(await Graph()));
    }

    [Fact]
    [Trait("Job", "trap: DYD-264 an issue with more than ten relations each way overflows into further pages, read until both lists end")]
    public async Task RelationsPastTheFirstPage_AreReadUntilBothListsEnd()
    {
        _linear.Serve(call => (call.Operation, call.Var("after"), call.Var("invAfter")) switch
        {
            ("ProjectIssues", _, _) => IssuesPage(Node(Issue(1),
                relations: Connection(Outgoing("r-a", "blocks", Issue(9, project: InOther)), more: true, cursor: "out1"),
                inverseRelations: Connection(Incoming("r-b", "related", Issue(8, project: InOther)), more: true, cursor: "in1"))),
            ("IssueRelationsPage", "out1", "in1") => RelationsPage(
                Connection(Outgoing("r-c", "blocks", Issue(7, project: InOther)), cursor: "out2"),
                Connection(Incoming("r-d", "blocks", Issue(6, project: InOther)), more: true, cursor: "in2")),
            // A finished list keeps its last cursor and answers an empty page.
            ("IssueRelationsPage", "out2", "in2") => RelationsPage(
                Connection("", cursor: "out2"),
                Connection(Incoming("r-e", "blocks", Issue(5, project: NoProject)), cursor: "in3")),
            _ => throw new InvalidOperationException($"unexpected {call.Operation} {call.Var("after")} {call.Var("invAfter")}"),
        });

        var graph = await Graph();

        Assert.Equal(["r-a", "r-b", "r-c", "r-d", "r-e"],
            graph.GetProperty("relations").EnumerateArray().Select(r => r.GetProperty("id").GetString()!).Order());
        Assert.Equal(["id-5", "id-6", "id-7", "id-8", "id-9"], Ids(graph, "external"));
        Assert.All(_linear.Calls.Where(call => call.Operation == "IssueRelationsPage"), call => Assert.Equal("id-1", call.Var("id")));
    }

    [Fact]
    [Trait("Job", "contract: plan API contract (b995a19) not_found 404 when an issue whose relations overflow is gone mid-read")]
    public async Task AnOverflowingIssueGoneMidRead_IsNotFound()
    {
        _linear.Serve(call => call.Operation == "ProjectIssues"
            ? IssuesPage(Node(Issue(1), relations: Connection("", more: true, cursor: "c")))
            : """{"data":{"issue":null}}""");
        Answer? answer = null;

        await MapRun.Serve(async browser => answer = await browser.Graph(), "--no-browser");

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (answer!.Status, answer.ErrorCode));
    }
}
