namespace DynaDocs.Tests.Map;

using System.Net;
using static LinearJson;

/// <summary>
/// The routes the map page reads, through a running <c>dydo map</c> with a fake Linear behind it:
/// <c>/api/teams</c>, <c>/api/projects</c> and <c>/api/graph</c> read Linear afresh with the user's key,
/// which never reaches the browser (dydo-commands-linear.md, DR 052 §1-§3), and every failure answers
/// the plan's error envelope (plan API contract, b995a19).
/// </summary>
public sealed class MapApiTests : IDisposable
{
    private readonly FakeLinear _linear = new();
    private readonly LinearIsolation _env;

    public MapApiTests() => _env = new LinearIsolation(_linear.Endpoint);

    public void Dispose()
    {
        _env.Dispose();
        _linear.Dispose();
    }

    private async Task<Answer> Browse(string path)
    {
        Answer? answer = null;
        await MapRun.Serve(async browser => answer = await browser.Get(path), "--no-browser");
        return answer!;
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map GET /api/teams (every team, across Linear's pages)")]
    public async Task Teams_ListsEveryTeam_AcrossPages()
    {
        _linear.Serve(call => call.Var("after") == null
            ? """{"data":{"teams":{"nodes":[{"id":"t2","key":"ZED","name":"zeta"},{"id":"t1","key":"DYD","name":"Dydo"}],"pageInfo":{"hasNextPage":true,"endCursor":"c1"}}}}"""
            : """{"data":{"teams":{"nodes":[{"id":"t3","key":"ALP","name":"Alpha"}],"pageInfo":{"hasNextPage":false,"endCursor":"c2"}}}}""");

        var answer = await Browse("/api/teams");

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        Assert.Equal(["t1 DYD Dydo", "t2 ZED zeta", "t3 ALP Alpha"],
            answer.Json.GetProperty("teams").EnumerateArray()
                .Select(team => $"{team.GetProperty("id")} {team.GetProperty("key")} {team.GetProperty("name")}").Order());
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map GET /api/projects?team= (the team's Projects across pages, status and dates or null)")]
    public async Task Projects_ListTheTeamsProjects_AcrossPages_WithStatusAndDates()
    {
        _linear.Serve(call => call.Var("after") == null
            ? """
              {"data":{"team":{"projects":{"nodes":[
                {"id":"p1","name":"Dated","url":"u1","status":{"name":"Completed","type":"completed"},
                 "targetDate":"2026-10-03","completedAt":"2026-09-20T10:00:00.000Z","canceledAt":null}
              ],"pageInfo":{"hasNextPage":true,"endCursor":"c1"}}}}}
              """
            : """
              {"data":{"team":{"projects":{"nodes":[
                {"id":"p2","name":"Undated","url":"u2","status":{"name":"Backlog","type":"backlog"},
                 "targetDate":null,"completedAt":null,"canceledAt":null}
              ],"pageInfo":{"hasNextPage":false,"endCursor":"c2"}}}}}
              """);

        var answer = await Browse("/api/projects?team=t1");

        Assert.Equal(HttpStatusCode.OK, answer.Status);
        Assert.All(_linear.Calls, call => Assert.Equal("t1", call.Var("teamId")));
        var projects = answer.Json.GetProperty("projects").EnumerateArray().ToDictionary(p => p.GetProperty("id").GetString()!);
        Assert.Equal(["p1", "p2"], projects.Keys.Order());
        Assert.Equal("completed", projects["p1"].GetProperty("status").GetProperty("type").GetString());
        Assert.Equal("2026-10-03", projects["p1"].GetProperty("targetDate").GetString());
        Assert.Equal("2026-09-20T10:00:00.000Z", projects["p1"].GetProperty("completedAt").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, projects["p2"].GetProperty("targetDate").ValueKind);
    }

    [Theory]
    [Trait("Job", "contract: plan API contract (b995a19) missing_parameter 400, before any Linear request")]
    [InlineData("/api/projects")]
    [InlineData("/api/projects?team=")]
    [InlineData("/api/graph")]
    [InlineData("/api/saved")]
    public async Task AMissingParameter_Is400_WithoutReadingLinear(string path)
    {
        var answer = await Browse(path);

        Assert.Equal((HttpStatusCode.BadRequest, "missing_parameter"), (answer.Status, answer.ErrorCode));
        Assert.Empty(_linear.Calls);
    }

    [Theory]
    [Trait("Job", "contract: plan API contract (b995a19) not_found 404 for a team or Project Linear lacks")]
    [InlineData("/api/projects?team=nope", """{"data":{"team":null}}""")]
    [InlineData("/api/graph?project=nope", NoProjectAnswer)]
    [InlineData("/api/graph?project=nope", """{"errors":[{"message":"Entity not found: Project","extensions":{"type":"invalid input"}}],"data":null}""")]
    public async Task ATeamOrProjectLinearLacks_IsNotFound(string path, string linear)
    {
        _linear.Serve(_ => linear);

        var answer = await Browse(path);

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), (answer.Status, answer.ErrorCode));
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-linear.md dydo map, DR 052 §1 (/api/graph reads Linear afresh on every request)")]
    public async Task Graph_ReadsLinearAfresh_OnEveryRequest()
    {
        var type = "unstarted";
        _linear.Serve(_ => IssuesPage(Node(Issue(1, type))));
        string? first = null, second = null;

        await MapRun.Serve(async browser =>
        {
            first = (await browser.Graph()).Json.GetProperty("issues")[0].GetProperty("state").GetProperty("type").GetString();
            type = "started";
            second = (await browser.Graph()).Json.GetProperty("issues")[0].GetProperty("state").GetProperty("type").GetString();
        }, "--no-browser");

        Assert.Equal(("unstarted", "started"), (first, second));
        Assert.Equal(2, _linear.CallsTo("ProjectIssues"));
    }

    [Fact]
    [Trait("Job", "trap: DYD-264 Linear rejects a personal key sent with the Bearer scheme, so the key goes bare")]
    public async Task EveryLinearRequest_CarriesTheKeyBare_AsAQuery()
    {
        _linear.Serve(call => call.Operation switch
        {
            "Teams" => """{"data":{"teams":{"nodes":[],"pageInfo":{"hasNextPage":false,"endCursor":null}}}}""",
            "TeamProjects" => """{"data":{"team":{"projects":{"nodes":[],"pageInfo":{"hasNextPage":false,"endCursor":null}}}}}""",
            _ => IssuesPage(Node(Issue(1))),
        });

        await MapRun.Serve(async browser =>
        {
            await browser.Get("/api/teams");
            await browser.Get("/api/projects?team=t1");
            await browser.Graph();
        }, "--no-browser");

        Assert.Equal(3, _linear.Calls.Count);
        Assert.All(_linear.Calls, call =>
        {
            Assert.Equal(FakeLinear.Key, call.Authorization);
            Assert.Equal(("POST", "application/json"), (call.Method, call.ContentType));
            Assert.StartsWith("query ", call.Query.TrimStart(), StringComparison.Ordinal);
            Assert.DoesNotContain("mutation", call.Query, StringComparison.Ordinal);
        });
    }

    [Theory]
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
        _linear.Fail(linearStatus, linearBody);

        var answer = await Browse($"/api/graph?project={ProjectId}");

        Assert.Equal((status, code), (answer.Status, answer.ErrorCode));
        Assert.DoesNotContain(FakeLinear.Key, answer.Body);
    }

    [Fact]
    [Trait("Job", "contract: plan API contract (b995a19) linear_error 502 when Linear cannot be reached")]
    public async Task AnUnreachableLinear_IsALinearError()
    {
        _env.Set("DYDO_LINEAR_ENDPOINT", $"http://127.0.0.1:{FakeLinear.FreePort()}/graphql");

        var answer = await Browse("/api/teams");

        Assert.Equal((HttpStatusCode.BadGateway, "linear_error"), (answer.Status, answer.ErrorCode));
        Assert.Contains("Could not reach Linear", answer.Json.GetProperty("error").GetProperty("message").GetString());
    }
}
