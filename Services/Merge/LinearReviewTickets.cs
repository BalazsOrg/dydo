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
        ReviewTicket? first = null;
        HashSet<string> asked = [];
        string? after = null;
        while (true)
        {
            var data = await linear.QueryAsync(Query, new() { ["id"] = key, ["after"] = after }, CancellationToken.None);
            var issue = data.GetProperty("issue");
            if (issue.ValueKind == JsonValueKind.Null)
                throw Unreadable(key, "it has no such ticket");
            var ticket = Ticket(issue);
            first ??= ticket;
            if (ticket != first)
                throw Unreadable(key, "it changed while it was read");
            var page = issue.GetProperty("comments");
            comments.AddRange(page.GetProperty("nodes").EnumerateArray().Select(comment => new ReviewComment(Text(comment, "url"), Text(comment, "body"))));
            var next = page.GetProperty("pageInfo").GetProperty("endCursor").GetString();
            if (!page.GetProperty("pageInfo").GetProperty("hasNextPage").GetBoolean())
                return ticket with { Comments = comments };
            after = next != null && asked.Add(next) ? next : throw new InvalidOperationException("Linear named no new page.");
        }
    }

    // Every field and label is read, whichever of them decides, so an answer broken anywhere counts as none.
    private static ReviewTicket Ticket(JsonElement issue)
    {
        var state = issue.GetProperty("state");
        var labels = issue.GetProperty("labels").GetProperty("nodes").EnumerateArray().Select(Label).ToList();
        return new ReviewTicket(Text(issue, "identifier"), Text(state, "name"), Text(state, "type") == "completed",
            labels.Contains(("Type", "Review")), Trashed(issue.GetProperty("trashed")), []);
    }

    // Null on a ticket that was never deleted; anything but a boolean says nothing.
    private static bool Trashed(JsonElement flag) => flag.ValueKind != JsonValueKind.Null && flag.GetBoolean();

    private static (string? Group, string Name) Label(JsonElement label)
    {
        var group = label.GetProperty("parent");
        return (group.ValueKind == JsonValueKind.Null ? null : Text(group, "name"), Text(label, "name"));
    }

    private static string Text(JsonElement element, string name) =>
        element.GetProperty(name).GetString() ?? throw new InvalidOperationException($"Linear gave no {name}.");

    private static MergeStop Unreadable(string key, string reason) =>
        MergeStop.Refused($"could not read Review {key} from Linear: {reason}; nothing merged - rerun once Linear answers for it");
}
