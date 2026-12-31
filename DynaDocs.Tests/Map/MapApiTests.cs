namespace DynaDocs.Tests.Map;

using System.Net;
using System.Text.Json;
using Dytest.TestTags;
using static LinearJson;

public sealed class MapApiTests : IDisposable
{
    private readonly LinearCase _case = LinearCase.Start();

    private FakeLinear Linear => _case.Linear;

    public void Dispose() => _case.Dispose();

    private async Task<Answer> Browse(string path)
    {
        Answer? answer = null;
        await MapRun.Serve(async browser => answer = await browser.Get(path), "--no-browser");
        return answer!;
    }

    private static string Team(string id, string key, string name) => $$"""{"id":"{{id}}","key":"{{key}}","name":"{{name}}"}""";

    private static string Teams(string nodes, string? cursor) =>
        """{"data":{"teams":""" + Page(nodes, cursor) + "}}";

    private static string Page(string nodes, string? cursor) =>
        $$"""{"nodes":[{{nodes}}],"pageInfo":{"hasNextPage":{{(cursor != null ? "true" : "false")}},"endCursor":{{Json(cursor)}}""" + "}}";

    private static string Project(string id, string name, string? target = null, string? completed = null, string? canceled = null) =>
        $$"""
        {"id":"{{id}}","name":"{{name}}","url":"https://linear.app/x/project/{{id}}","status":{"name":"Planned","type":"planned"},
         "targetDate":{{Json(target)}},"completedAt":{{Json(completed)}},"canceledAt":{{Json(canceled)}}}
        """;

    private static string Json(string? value) => value == null ? "null" : $"\"{value}\"";

    private static string Projects(string nodes, string? cursor) =>
        """{"data":{"team":{"projects":""" + Page(nodes, cursor) + "}}}";

    private static List<string> Names(Answer answer, string list) =>
        [.. answer.Json.GetProperty(list).EnumerateArray().Select(item => item.GetProperty("name").GetString()!)];

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo-commands-linear.md dydo map GET /api/teams (every team across pages, sorted by name, read afresh)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map GET /api/teams (every team across pages, sorted by name, read afresh)")]
    public async Task Teams_ListsEveryTeam_SortedByName_ReadAfresh()
    {
        var extra = "";
        Linear.Serve(call => call.Var("after") == null
            ? Teams(Team("t2", "ZED", "zeta") + "," + Team("t1", "DYD", "Dydo"), "c1")
            : Teams(Team("t3", "ALP", "Alpha") + extra, null));
        Answer? first = null, second = null;

        await MapRun.Serve(async browser =>
        {
            first = await browser.Get("/api/teams");
            extra = "," + Team("t4", "BET", "beta");
            second = await browser.Get("/api/teams");
        }, "--no-browser");

        Assert.Equal((HttpStatusCode.OK, "application/json"), (first!.Status, first.MediaType));
        Assert.Equal(["Alpha", "Dydo", "zeta"], Names(first, "teams"));
        Assert.Equal(["Alpha", "beta", "Dydo", "zeta"], Names(second!, "teams"));
        var team = first.Json.GetProperty("teams")[1];
        Assert.Equal(("t1", "DYD"), (team.GetProperty("id").GetString(), team.GetProperty("key").GetString()));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo-commands-linear.md dydo map GET /api/projects?team= (the team's Projects across pages, sorted by name, read afresh, with status and dates or null)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map GET /api/projects?team= (the team's Projects across pages, sorted by name, read afresh, with status and dates or null)")]
    public async Task Projects_ListTheTeamsProjects_SortedByName_ReadAfresh_WithStatusAndDates()
    {
        var extra = "";
        Linear.Serve(call => call.Var("after") == null
            ? Projects(Project("p1", "Dated", "2026-10-03", "2026-09-20T10:00:00.000Z", "2026-09-21T11:00:00.000Z"), "c1")
            : Projects(Project("p2", "undated") + extra, null));
        Answer? first = null, second = null;

        await MapRun.Serve(async browser =>
        {
            first = await browser.Get("/api/projects?team=t1");
            extra = "," + Project("p3", "Alpha");
            second = await browser.Get("/api/projects?team=t1");
        }, "--no-browser");

        Assert.All(Linear.Calls, call => Assert.Equal("t1", call.Var("teamId")));
        Assert.Equal((HttpStatusCode.OK, "application/json"), (first!.Status, first.MediaType));
        Assert.Equal(["Dated", "undated"], Names(first, "projects"));
        Assert.Equal(["Alpha", "Dated", "undated"], Names(second!, "projects"));
        var dated = first.Json.GetProperty("projects")[0];
        Assert.Equal(("p1", "https://linear.app/x/project/p1"), (dated.GetProperty("id").GetString(), dated.GetProperty("url").GetString()));
        Assert.Equal(("Planned", "planned"),
            (dated.GetProperty("status").GetProperty("name").GetString(), dated.GetProperty("status").GetProperty("type").GetString()));
        Assert.Equal(("2026-10-03", "2026-09-20T10:00:00.000Z", "2026-09-21T11:00:00.000Z"),
            (dated.GetProperty("targetDate").GetString(), dated.GetProperty("completedAt").GetString(), dated.GetProperty("canceledAt").GetString()));
        var undated = first.Json.GetProperty("projects")[1];
        Assert.All(new[] { "targetDate", "completedAt", "canceledAt" },
            date => Assert.Equal(JsonValueKind.Null, undated.GetProperty(date).ValueKind));
    }

    [Theory]
    [Feature("dydo.map"), EndToEndTest, Contract("plan API contract (b995a19) missing_parameter 400, before any Linear request")]
    [Trait("Job", "contract: plan API contract (b995a19) missing_parameter 400, before any Linear request")]
    [InlineData("/api/projects")]
    [InlineData("/api/projects?team=")]
    [InlineData("/api/graph")]
    [InlineData("/api/saved")]
    public async Task AMissingParameter_Is400_WithoutReadingLinear(string path)
    {
        var answer = await Browse(path);

        Assert.Equal((HttpStatusCode.BadRequest, "missing_parameter", "application/json"), (answer.Status, answer.ErrorCode, answer.MediaType));
        Assert.Empty(Linear.Calls);
    }

    [Theory]
    [Feature("dydo.map"), EndToEndTest, Contract("plan API contract (b995a19) not_found 404 for a team or Project Linear lacks")]
    [Trait("Job", "contract: plan API contract (b995a19) not_found 404 for a team or Project Linear lacks")]
    [InlineData("/api/projects?team=nope", """{"data":{"team":null}}""")]
    [InlineData("/api/graph?project=nope", NoProjectAnswer)]
    [InlineData("/api/graph?project=nope", """{"errors":[{"message":"Entity not found: Project","extensions":{"type":"invalid input"}}],"data":null}""")]
    public async Task ATeamOrProjectLinearLacks_IsNotFound(string path, string linear)
    {
        Linear.Serve(_ => linear);

        var answer = await Browse(path);

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (answer.Status, answer.ErrorCode));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("dydo-commands-linear.md dydo map, DR 052 §1 (/api/graph reads Linear afresh on every request)")]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map, DR 052 §1 (/api/graph reads Linear afresh on every request)")]
    public async Task Graph_ReadsLinearAfresh_OnEveryRequest()
    {
        var type = "unstarted";
        Linear.Serve(_ => IssuesPage(Node(Issue(1, type))));
        string? first = null, second = null;

        await MapRun.Serve(async browser =>
        {
            first = (await browser.Graph()).Json.GetProperty("issues")[0].GetProperty("state").GetProperty("type").GetString();
            type = "started";
            second = (await browser.Graph()).Json.GetProperty("issues")[0].GetProperty("state").GetProperty("type").GetString();
        }, "--no-browser");

        Assert.Equal(("unstarted", "started"), (first, second));
        Assert.Equal(2, Linear.CallsTo("MapIssues"));
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Trap("Linear rejects a personal key sent with the Bearer scheme, so the key goes bare")]
    [Trait("Job", "trap: DYD-264 Linear rejects a personal key sent with the Bearer scheme, so the key goes bare")]
    public async Task EveryLinearRequest_CarriesTheKeyBare_AsAQuery()
    {
        Linear.Serve(call => call.Operation switch
        {
            "Teams" => Teams("", null),
            "TeamProjects" => Projects("", null),
            _ => IssuesPage(Node(Issue(1))),
        });

        await MapRun.Serve(async browser =>
        {
            await browser.Get("/api/teams");
            await browser.Get("/api/projects?team=t1");
            await browser.Graph();
        }, "--no-browser");

        Assert.Equal(4, Linear.Calls.Count);
        Assert.All(Linear.Calls, call =>
        {
            Assert.Equal(FakeLinear.Key, call.Authorization);
            Assert.Equal(("POST", "application/json"), (call.Method, call.ContentType));
            Assert.StartsWith("query ", call.Query.TrimStart(), StringComparison.Ordinal);
            Assert.DoesNotContain("mutation", call.Query, StringComparison.Ordinal);
        });
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("DR 052 §3 (the key never reaches the browser, on any successful answer either)")]
    [Trait("Job", "contract: DR 052 §3 (the key never reaches the browser, on any successful answer either)")]
    public async Task NoSuccessfulAnswer_CarriesTheKey()
    {
        Linear.Serve(call => call.Operation switch
        {
            "Teams" => Teams(Team("t1", "DYD", "Dydo"), null),
            "TeamProjects" => Projects(Project("p1", "Map"), null),
            "MapLinkedIssues" => LinkedPage(Issue(9, project: InOther)),
            _ => IssuesPage(Node(Issue(1), inverseRelations: Connection(Incoming("r1", "blocks", Issue(9, project: InOther))))),
        });
        var answers = new List<Answer>();

        await MapRun.Serve(async browser =>
        {
            foreach (var path in new[] { "/", "/api/teams", "/api/projects?team=t1", $"/api/graph?project={ProjectId}", $"/api/saved?project={ProjectId}" })
                answers.Add(await browser.Get(path));
        }, "--no-browser");

        Assert.All(answers, answer =>
        {
            Assert.Equal(HttpStatusCode.OK, answer.Status);
            Assert.DoesNotContain(FakeLinear.Key, answer.Body);
        });
        Assert.NotEqual(JsonValueKind.Null, answers[^1].Json.GetProperty("snapshot").ValueKind);
    }

    [Theory]
    [Feature("dydo.map"), EndToEndTest, Contract("plan API contract (b995a19) error codes; DR 052 §3 (a Linear failure is named, the key never reaches the browser)")]
    [Trait("Job", "contract: plan API contract (b995a19) error codes; DR 052 §3 (a Linear failure is named, the key never reaches the browser)")]
    [InlineData(400, RejectedKey, HttpStatusCode.BadGateway, "linear_auth")]
    [InlineData(200, RejectedKey, HttpStatusCode.BadGateway, "linear_auth")]
    [InlineData(400, RateLimited, HttpStatusCode.ServiceUnavailable, "linear_rate_limited")]
    [InlineData(429, "slow down", HttpStatusCode.ServiceUnavailable, "linear_rate_limited")]
    [InlineData(200, """{"errors":[{"message":"Field 'x' is unknown"}],"data":null}""", HttpStatusCode.BadGateway, "linear_error")]
    [InlineData(200, """{"errors":[{"message":"partial"}],"data":{"project":null}}""", HttpStatusCode.BadGateway, "linear_error")]
    [InlineData(200, """{"errors":[{"extensions":{"code":"X"}}]}""", HttpStatusCode.BadGateway, "linear_error")]
    [InlineData(500, "<html>oops</html>", HttpStatusCode.BadGateway, "linear_error")]
    [InlineData(200, """{"data":null}""", HttpStatusCode.BadGateway, "linear_error")]
    [InlineData(200, "not json", HttpStatusCode.BadGateway, "linear_error")]
    [InlineData(200, """{"data":{"project":{"id":"p"}}}""", HttpStatusCode.BadGateway, "linear_error")]
    [InlineData(200, """{"data":{"project":{"id":"p","name":"n","url":"u","issues":{"pageInfo":{"hasNextPage":false},"nodes":[{"id":null}]}}}}""",
        HttpStatusCode.BadGateway, "linear_error")]
    public async Task ALinearFailure_AnswersOneErrorCode_WithoutTheKey(int linearStatus, string linearBody, HttpStatusCode status, string code)
    {
        Linear.Fail(linearStatus, linearBody);

        var answer = await Browse($"/api/graph?project={ProjectId}");

        Assert.Equal((status, code, "application/json"), (answer.Status, answer.ErrorCode, answer.MediaType));
        Assert.DoesNotContain(FakeLinear.Key, answer.Body);
    }

    [Fact]
    [Feature("dydo.map"), EndToEndTest, Contract("plan API contract (b995a19) linear_error 502 when Linear cannot be reached")]
    [Trait("Job", "contract: plan API contract (b995a19) linear_error 502 when Linear cannot be reached")]
    public async Task AnUnreachableLinear_IsALinearError()
    {
        _case.Env.Set("DYDO_LINEAR_ENDPOINT", $"http://127.0.0.1:{LoopbackServer.FreePort()}/graphql");

        var answer = await Browse("/api/teams");

        Assert.Equal((HttpStatusCode.BadGateway, "linear_error"), (answer.Status, answer.ErrorCode));
        Assert.Contains("Could not reach Linear", answer.Json.GetProperty("error").GetProperty("message").GetString());
    }
}
