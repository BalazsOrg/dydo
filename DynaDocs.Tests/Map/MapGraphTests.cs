namespace DynaDocs.Tests.Map;

using System.Net;
using System.Text.Json;
using Dytest.TestTags;
using static LinearJson;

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
    [Feature("dydo.map"), EndToEndTest, Contract("DR 052 §1 (every issue the map shows, across Linear's pages)")]
    [Trait("Job", "contract: DR 052 §1 (every issue the map shows, across Linear's pages)")]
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
        Assert.All(Linear.Calls.Where(call => call.Operation == "MapIssues"), call => Assert.Equal(ProjectId, call.Var("projectId")));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("plan API contract (b995a19) Graph project and Issue fields: state with colour, assignee, parent, team, project, labels with colour; when it was opened and closed")]
    [Trait("Job", "contract: plan API contract (b995a19) Graph project and Issue fields: state with colour, assignee, parent, team, project, labels with colour; DYD-3250 when it was opened and closed")]
    public async Task EachIssue_CarriesItsFields()
    {
        Linear.Serve(_ => IssuesPage(string.Join(",",
            Node(Issue(1, assignee: "Ada", labels: Labels("Feature"))),
            Node(Issue(2, "duplicate", parent: Parent(1), labels: "null")))));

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
        Assert.Equal(("2026-12-01T09:00:00.000Z", null), (one.GetProperty("createdAt").GetString(), one.GetProperty("closedAt").GetString()));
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
    [Feature("dydo.map"), EndToEndTest, Contract("plan API contract (b995a19) only blocks and related are kept, once each; duplicate and similar are dropped")]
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
    [Feature("dydo.map"), EndToEndTest, Contract("DR 052 §5 (a far end outside the Project is external, with its Project or none)")]
    [Trait("Job", "contract: DR 052 §5 (a far end outside the Project is external, with its Project or none)")]
    public async Task FarEndsOutsideTheProject_AreExternal_WithTheirProjectOrNone()
    {
        new LinearBoard().Add(1).Add(8, project: NoProject).Add(9, project: InOther)
            .Related(1, 9).Blocks(8, 1).Blocks(9, 1).ServeOn(Linear);

        var graph = await Graph();

        Assert.Equal(["id-1"], Ids(graph, "issues"));
        Assert.Equal(["id-8", "id-9"], Ids(graph, "external"));
        var external = graph.GetProperty("external").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetString()!);
        Assert.Equal(JsonValueKind.Null, external["id-8"].GetProperty("project").ValueKind);
        Assert.Equal("p-other", external["id-9"].GetProperty("project").GetProperty("id").GetString());
        Assert.Equal(["r-blocks-8-1 blocks id-8>id-1", "r-blocks-9-1 blocks id-9>id-1", "r-related-1-9 related id-1>id-9"], Relations(graph));
    }

    [Theory]
    [Feature("dydo.map"), EndToEndTest, Contract("DR 052 §5 (archived issues are excluded with every relation touching one)")]
    [Trait("Job", "contract: DR 052 §5 (archived issues are excluded with every relation touching one)")]
    [InlineData("member")]
    [InlineData("outgoing far end")]
    [InlineData("incoming far end")]
    public async Task AnArchivedIssue_IsExcluded_WithEveryRelationTouchingIt(string where)
    {
        var board = new LinearBoard().Add(1);
        _ = where switch
        {
            "member" => board.Add(3, archived: true).Blocks(3, 1),
            "outgoing far end" => board.Add(9, project: InOther, archived: true).Blocks(1, 9),
            _ => board.Add(9, project: NoProject, archived: true).Related(9, 1),
        };
        board.ServeOn(Linear);

        var graph = await Graph();

        Assert.Equal(["id-1"], Ids(graph, "issues"));
        Assert.Empty(Ids(graph, "external"));
        Assert.Empty(Relations(graph));
    }

    [Theory]
    [Feature("dydo.map"), EndToEndTest, Contract("DR 052 §5 (a resolved blocker keeps its blocks relation)")]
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
    [Feature("dydo.map"), EndToEndTest, Trap("an issue with more relations than one page holds overflows into further pages, read until both lists end")]
    [Trait("Job", "trap: DYD-264 an issue with more relations than one page holds overflows into further pages, read until both lists end")]
    public async Task RelationsPastTheFirstPage_AreReadUntilBothListsEnd()
    {
        static string Out(int from, int to) =>
            string.Join(",", Enumerable.Range(from, to - from + 1).Select(n => Outgoing($"r-o{n}", "blocks", $"\"id\":\"id-{n}\"")));
        static string In(int from, int to) =>
            string.Join(",", Enumerable.Range(from, to - from + 1).Select(n => Incoming($"r-i{n}", "related", $"\"id\":\"id-{n}\"")));
        Linear.Serve(call => (call.Operation, call.Var("after")) switch
        {
            ("MapIssues", _) => IssuesPage(Node(Issue(1),
                relations: Connection(Out(101, 125), more: true, cursor: "out1"),
                inverseRelations: Connection(In(201, 225), more: true, cursor: "in1"))),
            ("IssueOutgoingPage", "out1") => MorePage("relations", Connection(Out(126, 128))),
            ("IssueIncomingPage", "in1") => MorePage("inverseRelations", Connection(In(226, 227), more: true, cursor: "in2")),
            ("IssueIncomingPage", "in2") => MorePage("inverseRelations", Connection(In(228, 228))),
            ("MapLinkedIssues", _) => LinkedPage([.. Enumerable.Range(101, 28).Concat(Enumerable.Range(201, 28)).Select(n => Issue(n, project: InOther))]),
            _ => throw new InvalidOperationException($"unexpected {call.Operation} {call.Var("after")}"),
        });

        var graph = await Graph();

        var expected = Enumerable.Range(101, 28).Select(n => $"r-o{n}").Concat(Enumerable.Range(201, 28).Select(n => $"r-i{n}"));
        Assert.Equal(expected.Order(), graph.GetProperty("relations").EnumerateArray().Select(r => r.GetProperty("id").GetString()!).Order());
        Assert.Equal(Enumerable.Range(101, 28).Concat(Enumerable.Range(201, 28)).Select(n => $"id-{n}").Order(), Ids(graph, "external"));
        Assert.Equal(6, Linear.Calls.Count);
        Assert.All(Linear.Calls.Where(call => call.Operation.EndsWith("Page", StringComparison.Ordinal)), call => Assert.Equal("id-1", call.Var("id")));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("plan API contract (b995a19) not_found 404 when an issue whose relations overflow is gone mid-read")]
    [Trait("Job", "contract: plan API contract (b995a19) not_found 404 when an issue whose relations overflow is gone mid-read")]
    public async Task AnOverflowingIssueGoneMidRead_IsNotFound()
    {
        Linear.Serve(call => call.Operation == "MapIssues"
            ? IssuesPage(Node(Issue(1), relations: Connection("", more: true, cursor: "c")))
            : """{"data":{"issue":null}}""");
        Answer? answer = null;

        await MapRun.Serve(async browser => answer = await browser.Graph(), "--no-browser");

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (answer!.Status, answer.ErrorCode));
    }
}
