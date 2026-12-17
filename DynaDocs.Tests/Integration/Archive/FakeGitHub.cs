namespace DynaDocs.Tests.Integration.Archive;

using System.Text;
using System.Text.Json.Nodes;

/// <summary>
/// The case's <c>gh</c>: a script on the case's PATH that answers each request from files the case
/// wrote, and never reaches the network. It reads a request the way GitHub's API does: a REST call
/// on <c>repos/&lt;owner&gt;/&lt;repo&gt;</c> is the repository's metadata; a GraphQL query that
/// asks for a ref's <c>associatedPullRequests</c> is the "heads" listing; one that asks for the
/// repository's <c>pullRequests</c> is the "own" listing. Each listing is paged by its
/// <c>endCursor</c> variable: the first page answers <c>endCursor=null</c>, a later page the cursor
/// the earlier page returned. A request with no scripted answer exits 98. Every call's arguments are
/// kept, one per line, in the order they came.
/// </summary>
internal sealed class FakeGitHub(string state)
{
    /// <summary>The answer file for a request kind and page: "metadata", "heads", "own" or "other"; "first" or a cursor.</summary>
    public void Answer(string kind, string page, JsonNode body, int exit = 0)
    {
        File.WriteAllText(Path.Combine(state, $"{kind}-{page}.json"), body.ToJsonString(), new UTF8Encoding(false));
        if (exit != 0)
            File.WriteAllText(Path.Combine(state, $"{kind}-{page}.exit"), exit.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>The REST repository object GitHub documents: node_id, full_name, visibility, private, fork, forks_count.</summary>
    public void Repository(string slug, string visibility = "public", bool fork = false, int forks = 0, string id = "R_fake") =>
        Answer("metadata", "first", new JsonObject
        {
            ["node_id"] = id, ["full_name"] = slug, ["visibility"] = visibility,
            ["private"] = visibility != "public", ["fork"] = fork, ["forks_count"] = forks,
        });

    /// <summary>
    /// A public repository whose branch <paramref name="branch"/> sits at <paramref name="oid"/>, or is
    /// absent when it is null, and in which no pull request is open: one empty page of each listing.
    /// </summary>
    public void NoOpenPullRequests(string slug, string branch, string? oid, string id = "R_fake")
    {
        Repository(slug, id: id);
        Answer("heads", "first", Listing(id, slug, branch, oid, associated: true, Page([], 0, null, hasNext: false)));
        Answer("own", "first", Listing(id, slug, branch, oid, associated: false, Page([], 0, null, hasNext: false)));
    }

    /// <summary>A GraphQL pull-request connection page: totalCount, pageInfo and nodes.</summary>
    public static JsonObject Page(JsonArray nodes, int total, string? endCursor, bool hasNext) => new()
    {
        ["totalCount"] = total,
        ["pageInfo"] = new JsonObject { ["hasNextPage"] = hasNext, ["endCursor"] = endCursor },
        ["nodes"] = nodes,
    };

    /// <summary>
    /// The GraphQL answer for a repository and its <c>refs/heads/&lt;branch&gt;</c>: the ref's
    /// associatedPullRequests page when <paramref name="associated"/>, else the repository's pullRequests page.
    /// </summary>
    public static JsonObject Listing(string id, string slug, string branch, string? oid, bool associated, JsonObject page)
    {
        JsonObject? reference = oid == null ? null : new JsonObject
        {
            ["id"] = "REF_" + branch, ["name"] = branch, ["prefix"] = "refs/heads/",
            ["repository"] = new JsonObject { ["id"] = id, ["nameWithOwner"] = slug },
            ["target"] = new JsonObject { ["oid"] = oid },
        };
        if (associated && reference != null)
            reference["associatedPullRequests"] = page;
        var repository = new JsonObject { ["id"] = id, ["nameWithOwner"] = slug, ["ref"] = reference };
        if (!associated)
            repository["pullRequests"] = page;
        return new JsonObject { ["data"] = new JsonObject { ["repository"] = repository } };
    }

    /// <summary>Every call the fake answered or refused, in order, each as its arguments.</summary>
    public IReadOnlyList<string[]> Calls()
    {
        var count = Path.Combine(state, "count");
        if (!File.Exists(count))
            return [];
        var calls = int.Parse(File.ReadAllText(count).Trim(), System.Globalization.CultureInfo.InvariantCulture);
        return [.. Enumerable.Range(1, calls).Select(n => Path.Combine(state, $"call-{n}.args"))
            .Select(file => File.Exists(file) ? File.ReadAllLines(file) : [])];
    }

    // POSIX shell builtins only: the case's PATH holds no cat, sed or curl.
    internal const string Script = """
        #!/bin/sh
        state=${0%/*}/../gh
        n=0
        if [ -f "$state/count" ]; then read -r n < "$state/count"; fi
        n=$((n + 1))
        printf '%s\n' "$n" > "$state/count"
        : > "$state/call-$n.args"
        kind=other
        page=first
        for arg in "$@"; do
          printf '%s\n' "$arg" >> "$state/call-$n.args"
          case "$arg" in
            repos/*) kind=metadata ;;
            query=*associatedPullRequests*) kind=heads ;;
            query=*pullRequests*) if [ "$kind" != heads ]; then kind=own; fi ;;
            endCursor=null) page=first ;;
            endCursor=*) page=${arg#endCursor=} ;;
          esac
        done
        case "$page" in
          */*|.*|'') echo "fake gh: refused page $page" >&2; exit 98 ;;
        esac
        answer=$state/$kind-$page
        if [ ! -f "$answer.json" ]; then echo "fake gh: no scripted answer for $kind $page" >&2; exit 98; fi
        while IFS= read -r line || [ -n "$line" ]; do printf '%s\n' "$line"; done < "$answer.json"
        code=0
        if [ -f "$answer.exit" ]; then read -r code < "$answer.exit"; fi
        exit "$code"
        """;
}
