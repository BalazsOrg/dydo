namespace DynaDocs.Services.Merge;

using System.Text.Json;
using DynaDocs.Services.Map;

/// <summary>
/// Review tickets read from Linear with <c>LINEAR_API_KEY</c>, read-only. The endpoint is fixed: the
/// <c>DYDO_LINEAR_ENDPOINT</c> seam of <c>dydo map</c> does not reach the merge's evidence. Without a key, or without a
/// whole answer, the merge is refused with the reason.
/// </summary>
internal sealed class LinearReviewTickets(string? apiKey, HttpMessageHandler? handler = null) : IReviewTickets
{
    private const string Query = """
        query ReviewTicket($id: String!, $after: String) {
          issue(id: $id) {
            identifier trashed
            state { name type }
            labels(first: 50) { nodes { name parent { name } } }
            comments(first: 100, after: $after) {
              nodes { url body }
              pageInfo { hasNextPage endCursor }
            }
          }
        }
        """;

    private static readonly Uri Endpoint = new("https://api.linear.app/graphql");

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    public static LinearReviewTickets FromEnvironment() => new(Environment.GetEnvironmentVariable("LINEAR_API_KEY"));

    public ReviewTicket Read(string key)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw MergeStop.Refused($"LINEAR_API_KEY is not set, so Review {key} cannot be read; nothing merged - "
                + "set a Linear personal API key (dydo map without one prints how) and rerun");
        try
        {
            return ReadAsync(key, apiKey).GetAwaiter().GetResult();
        }
        catch (MapApiException ex)
        {
            throw Unreadable(key, ex.Message);
        }
        // An answer of another shape than the query asks for is no evidence.
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
        {
            throw Unreadable(key, "its answer is incomplete");
        }
    }

    private async Task<ReviewTicket> ReadAsync(string key, string authorization)
    {
        using var http = handler == null ? new HttpClient() : new HttpClient(handler, disposeHandler: false);
        http.Timeout = Patience;
        var linear = new LinearGraphQL(http, Endpoint, authorization);
        List<ReviewComment> comments = [];
        string? after = null;
        while (true)
        {
            var data = await linear.QueryAsync(Query, new() { ["id"] = key, ["after"] = after }, CancellationToken.None);
            var issue = data.GetProperty("issue");
            if (issue.ValueKind == JsonValueKind.Null)
                throw Unreadable(key, "it has no such ticket");
            var page = issue.GetProperty("comments");
            comments.AddRange(page.GetProperty("nodes").EnumerateArray().Select(comment => new ReviewComment(Text(comment, "url"), Text(comment, "body"))));
            if (!page.GetProperty("pageInfo").GetProperty("hasNextPage").GetBoolean())
                return Ticket(issue, comments);
            var next = Text(page.GetProperty("pageInfo"), "endCursor");
            after = next != after ? next : throw new InvalidOperationException("Linear gave the same page again.");
        }
    }

    private static ReviewTicket Ticket(JsonElement issue, List<ReviewComment> comments)
    {
        var state = issue.GetProperty("state");
        return new ReviewTicket(Text(issue, "identifier"), Text(state, "name"), Text(state, "type") == "completed",
            issue.GetProperty("labels").GetProperty("nodes").EnumerateArray().Any(IsReviewType),
            Trashed(issue.GetProperty("trashed")), comments);
    }

    // Null on a ticket that was never deleted; anything but a boolean says nothing.
    private static bool Trashed(JsonElement flag) => flag.ValueKind != JsonValueKind.Null && flag.GetBoolean();

    private static bool IsReviewType(JsonElement label) =>
        Text(label, "name") == "Review" && label.GetProperty("parent") is { ValueKind: JsonValueKind.Object } group && Text(group, "name") == "Type";

    private static string Text(JsonElement element, string name) =>
        element.GetProperty(name).GetString() ?? throw new InvalidOperationException($"Linear gave no {name}.");

    private static MergeStop Unreadable(string key, string reason) =>
        MergeStop.Refused($"could not read Review {key} from Linear: {reason}; nothing merged - rerun once Linear answers for it");
}
