namespace DynaDocs.Tests.Map;

using System.Text.RegularExpressions;

/// <summary>
/// What each query dydo sends must select, for <see cref="FakeLinear"/>'s answers to be what Linear would
/// send it: every field the fake answers with and dydo reads, and every cursor and id bound to its
/// variable. A query missing any of them is refused, as Linear would leave the field out. An issue's
/// labels are read ten at a time and never followed (DR 063 §2), so their <c>first: 10</c> is required.
/// </summary>
internal static partial class LinearQueries
{
    private const string Issue = """
        id identifier title url archivedAt priority createdAt completedAt canceledAt
        state { name type color } assignee { name } parent { id identifier }
        team { id key } project { id name } labels(first: 10) { nodes { name color } }
        """;

    private const string PageInfo = "pageInfo { hasNextPage endCursor }";

    private const string Comments = $"comments {{ nodes {{ createdAt body parent {{ id }} }} {PageInfo} }}";

    private const string Outgoing = $"nodes {{ id type relatedIssue {{ id }} }} {PageInfo}";

    private const string Incoming = $"nodes {{ id type issue {{ id }} }} {PageInfo}";

    // What the survey reads of an issue's blockers.
    private const string Blockers = $"inverseRelations {{ nodes {{ id type issue {{ id project {{ id }} }} }} {PageInfo} }}";

    private const string OpenTickets = """{ state: { type: { nin: ["completed", "canceled", "duplicate"] } } }""";

    // The ids of the five tickets above an issue, and its relations with each far end's id alone.
    private const string Links = $$"""
        parent { id parent { id parent { id parent { id parent { id } } } } }
        relations { {{Outgoing}} } inverseRelations { {{Incoming}} }
        """;

    // What the board and the map compute from besides: signs of life, thread links, verdicts and the parent's state.
    private const string Work = $$"""
        {{Issue}} {{Links}}
        parent { state { type } labels(first: 10) { nodes { name color } } }
        attachments { nodes { createdAt title url } {{PageInfo}} } {{Comments}}
        """;

    // Open tickets, and those closed in the last three days (dydo 4.0.0 S19).
    private const string MapWindow =
        """{ state: { type: { nin: ["completed", "canceled", "duplicate"] } } } { completedAt: { gte: "-P3D" } } { canceledAt: { gte: "-P3D" } }""";

    private const string CompletedReviews =
        """{ and: [{ state: { type: { eq: "completed" } } }, { labels: { some: { name: { eq: "Review" } } } }] }""";

    public static readonly IReadOnlyDictionary<string, string> Required = new Dictionary<string, string>
    {
        ["Teams"] = $$"""
            query Teams($after: String) { teams(after: $after) { nodes { id key name } {{PageInfo}} } }
            """,
        ["TeamProjects"] = $$"""
            query TeamProjects($teamId: String!, $after: String) {
              team(id: $teamId) { projects(after: $after) {
                nodes { id name url status { name type } targetDate completedAt canceledAt } {{PageInfo}} } }
            }
            """,
        ["ProjectIssues"] = $$"""
            query ProjectIssues($projectId: String!, $after: String) {
              project(id: $projectId) { id name issues(after: $after, filter: {{OpenTickets}}) { {{PageInfo}} nodes {
                {{Issue}} parent { project { id } labels(first: 10) { nodes { name color } } } {{Blockers}} } } }
            }
            """,
        // Linear's hasBlockedByRelations misses a ticket whose blockers are all closed (DYD-4189).
        ["FreeLinkedIssues"] = $$"""
            query FreeLinkedIssues($after: String) {
              issues(after: $after, filter: { and: [{{OpenTickets}}, { assignee: { null: true } }, { hasRelatedRelations: { eq: true } }] }) {
                nodes { id project { id } {{Blockers}} } {{PageInfo}} }
            }
            """,
        ["LongLinkedIssues"] = $$"""
            query LongLinkedIssues($after: String) { issues(after: $after) { nodes { id {{Blockers}} } {{PageInfo}} } }
            """,
        ["SurveyLinkedIssues"] = $$"""
            query SurveyLinkedIssues($after: String) { issues(after: $after) { nodes { {{Issue}} } {{PageInfo}} } }
            """,
        ["MapIssues"] = $$"""
            query MapIssues($projectId: String!, $after: String) {
              project(id: $projectId) { id name url issues(after: $after) { {{PageInfo}} nodes { {{Work}} } } }
            }
            """,
        ["MapAncestors"] = $$"""
            query MapAncestors($after: String) { issues(after: $after) { nodes { {{Work}} } {{PageInfo}} } }
            """,
        // The Reviews closed before the window that may judge a drawn ticket (DYD-3873).
        ["MapReviewsOf"] = $$"""
            query MapReviewsOf($after: String) { issues(after: $after) { nodes { id identifier title parent { id } } {{PageInfo}} } }
            """,
        // An entry takes in later changes, so its updatedAt is the last change and its createdAt is not (DYD-3872).
        ["LastChanges"] = $$"""
            query LastChanges($after: String) { issues(after: $after) { nodes { id history(first: 1, orderBy: updatedAt) { nodes { updatedAt } } } {{PageInfo}} } }
            """,
        ["MapOlderReviews"] = $$"""
            query MapOlderReviews($after: String) { issues(after: $after) { nodes { {{Work}} } {{PageInfo}} } }
            """,
        // The map names and counts the closed tickets it leaves out, and reads no more of them (DYD-5204).
        ["ClosedInside"] = $$"""
            query ClosedInside($after: String) { issues(after: $after) { nodes { id parent { id } } {{PageInfo}} } }
            """,
        ["BoardBlockers"] = $$"""
            query BoardBlockers($after: String) { issues(after: $after) { nodes { id identifier } {{PageInfo}} } }
            """,
        ["MapClosedBlockers"] = $$"""
            query MapClosedBlockers($after: String) { issues(after: $after) { nodes { id identifier title } {{PageInfo}} } }
            """,
        ["MapLinkedIssues"] = $$"""
            query MapLinkedIssues($after: String) { issues(after: $after) { nodes { {{Issue}} } {{PageInfo}} } }
            """,
        ["IssueOutgoingPage"] = $$"""
            query IssueOutgoingPage($id: String!, $after: String) { issue(id: $id) { relations(after: $after) { {{Outgoing}} } } }
            """,
        ["IssueIncomingPage"] = $$"""
            query IssueIncomingPage($id: String!, $after: String) { issue(id: $id) { inverseRelations(after: $after) { {{Incoming}} } } }
            """,
        // The board asks Linear for open work, recent closures and completed Reviews (dydo 4.0.0 S21, S22).
        ["BoardIssues"] = $$"""
            query BoardIssues($projectId: String!, $after: String) {
              project(id: $projectId) { id name status { type }
              documents(filter: { title: { startsWith: "Spec:" } }) { nodes { title url } }
              issues(after: $after, filter: { or: [
                {{MapWindow}}
                { and: [{ state: { type: { eq: "completed" } } }, { labels: { some: { name: { eq: "Review" } } } }] }
              ] }) { {{PageInfo}} nodes { {{Work}} } } }
            }
            """,
        ["LinkedIssues"] = $$"""
            query LinkedIssues($after: String) { issues(after: $after) { nodes { id labels(filter: { name: { eq: "Review" } }) { nodes { name } } } {{PageInfo}} } }
            """,
        ["IssueCommentsPage"] = $$"""
            query IssueCommentsPage($id: String!, $after: String) { issue(id: $id) { {{Comments.Replace("comments", "comments(after: $after)", StringComparison.Ordinal)}} } }
            """,
    };

    /// <summary>Whether <paramref name="call"/> filters its tickets to those the map shows.</summary>
    public static bool AsksForTheMapWindow(LinearCall call) =>
        Flat(call.Query).Contains(Flat(MapWindow), StringComparison.Ordinal);

    /// <summary>Whether that filter lets completed Reviews through too, however old.</summary>
    public static bool AsksForCompletedReviews(LinearCall call) =>
        Flat(call.Query).Contains(Flat(CompletedReviews), StringComparison.Ordinal);

    /// <summary>
    /// Whether <paramref name="call"/> asks for this older Review: by its id, by its parent's, or by a piece of its title.
    /// The rest of the filter is the same in every such call, and one without it asks for nothing.
    /// </summary>
    public static bool AsksForTheReview(LinearCall call, int number, string title, int? parent)
    {
        var query = Flat(call.Query);
        return query.Contains(Flat($$$"""{ project: { id: { eq: "{{{LinearJson.ProjectId}}}" } } }, {{{CompletedReviews}}}, { completedAt: { lt: "-P3D" } }"""), StringComparison.Ordinal)
            && (Ids(query.Replace("{parent:{id:", "{parent:{", StringComparison.Ordinal), "{id:{in:[").Contains($"\"id-{number}\"", StringComparison.Ordinal)
                || (parent is { } above && Ids(query, "{parent:{id:{in:[").Contains($"\"id-{above}\"", StringComparison.Ordinal))
                || TitlePiece().Matches(call.Query).Any(piece => title.Contains(piece.Groups[1].Value, StringComparison.Ordinal)));
    }

    /// <summary>Whether <paramref name="call"/> asks for the Project's closed tickets under this parent.</summary>
    public static bool AsksForClosedUnder(LinearCall call, int parent)
    {
        var query = Flat(call.Query);
        return query.Contains(Flat($$$"""{ project: { id: { eq: "{{{LinearJson.ProjectId}}}" } } }, { state: { type: { in: ["completed", "canceled", "duplicate"] } } }"""), StringComparison.Ordinal)
            && Ids(query, "{parent:{id:{in:[").Contains($"\"id-{parent}\"", StringComparison.Ordinal);
    }

    private static string Ids(string query, string opening) =>
        query.IndexOf(opening, StringComparison.Ordinal) is >= 0 and var at ? query[at..query.IndexOf(']', at)] : "";

    [GeneratedRegex("""title: \{ contains: "([^"]+)" \}""")]
    private static partial Regex TitlePiece();

    /// <summary>Why Linear would not answer <paramref name="call"/> as the fake does, or null.</summary>
    public static string? Refusal(LinearCall call)
    {
        if (!Required.TryGetValue(call.Operation, out var required))
            return $"unknown operation '{call.Operation}'";
        if (GraphQLShape.Missing(call.Query, required) is { } missing)
            return $"{call.Operation} lacks {missing}";
        // Whether Linear takes one is unknown, so dydo never sends it (DYD-4604).
        if (Flat(call.Query).Contains("in:[]", StringComparison.Ordinal))
            return $"{call.Operation} filters on an empty list";
        return GraphQLShape.RequiredVariables(call.Query).FirstOrDefault(name => call.Var(name) is null) is { } unbound
            ? $"{call.Operation} sent no ${unbound}"
            : null;
    }

    // GraphQL reads a comma as white space.
    private static string Flat(string query) => string.Concat(query.Where(c => c != ',' && !char.IsWhiteSpace(c)));
}
