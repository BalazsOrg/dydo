namespace DynaDocs.Tests.Merge;

using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using DynaDocs.Services.Merge;

/// <summary>
/// Linear as <c>dydo merge</c> reads one Review ticket, behind its HTTP client: no case reaches the network. Every
/// ticket is <see cref="Key"/>, a finished Review whose one comment repeats the PR's review section, as a
/// reviewer writes both; a test changes the one fact it is about. It records each request.
/// </summary>
internal sealed class FakeReviews(Func<string> body) : HttpMessageHandler
{
    public const string Key = "DYD-9";
    public const string ApiKey = "lin_api_fake_key_for_tests";
    public const string CommentUrl = "https://linear.app/acme/issue/DYD-9/review#comment-1";

    /// <summary>Each request's Authorization header and variables.</summary>
    public List<(string? Authorization, JsonObject Variables)> Calls { get; } = [];

    /// <summary>The key <c>dydo merge</c> finds in its environment.</summary>
    public string? Configured { get; set; } = ApiKey;

    public JsonObject State { get; set; } = new() { ["name"] = "Done", ["type"] = "completed" };

    public JsonArray Labels { get; set; } = [Label("Review", "Type"), Label("AFK", "Mode")];

    public bool Trashed { get; set; }

    /// <summary>The comments, a page each; null repeats the PR's review section.</summary>
    public string[][]? Pages { get; set; }

    /// <summary>One field of the ticket, or its comments' <c>pageInfo</c>, replaced with this JSON.</summary>
    public (string Field, string Json)? Broken { get; set; }

    /// <summary>The only page <see cref="Broken"/> is on; null for every page.</summary>
    public int? BrokenPage { get; set; }

    /// <summary>What Linear answers instead of the ticket; an exception is thrown as the client would see it.</summary>
    public Func<HttpResponseMessage>? Instead { get; set; }

    /// <summary>The tickets as <c>dydo merge</c> reads them, through its own Linear client.</summary>
    public IReviewTickets Tickets() => new LinearReviewTickets(Configured, this);

    public static JsonObject Label(string name, string? group) =>
        new() { ["name"] = name, ["parent"] = group == null ? null : new JsonObject { ["name"] = group } };

    public static HttpResponseMessage Reply(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var sent = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
        var variables = sent["variables"]!.AsObject();
        if (Calls.Count > 100)
            throw new NotSupportedException("the fake Linear is asked for the same pages without end");
        Calls.Add((request.Headers.TryGetValues("Authorization", out var values) ? values.Single() : null, variables));
        if (Instead != null)
            return Instead();

        var pages = Pages ?? [[body()]];
        var page = int.TryParse(variables["after"]?.GetValue<string>(), out var cursor) ? cursor : 0;
        var comments = pages[page].Select((text, index) => (JsonNode)new JsonObject
        {
            ["url"] = CommentUrl[..^1] + (page * 10 + index + 1),
            ["body"] = text
        });
        var issue = new JsonObject
        {
            ["identifier"] = variables["id"]!.GetValue<string>(),
            ["trashed"] = Trashed,
            ["state"] = State.DeepClone(),
            ["labels"] = new JsonObject { ["nodes"] = Labels.DeepClone() },
            ["comments"] = new JsonObject
            {
                ["nodes"] = new JsonArray([.. comments]),
                ["pageInfo"] = new JsonObject { ["hasNextPage"] = page + 1 < pages.Length, ["endCursor"] = (page + 1).ToString() }
            }
        };
        if (Broken is var (field, json) && (BrokenPage ?? page) == page)
            (field == "pageInfo" ? issue["comments"]! : issue)[field] = JsonNode.Parse(json);
        return Reply(HttpStatusCode.OK, new JsonObject { ["data"] = new JsonObject { ["issue"] = issue } }.ToJsonString());
    }
}
