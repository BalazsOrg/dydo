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
/// the earlier page returned. Like GitHub, it answers only for the repository and ref it was asked
/// about: once <see cref="Target"/> names them, a request for any other repository or ref, or a
/// GraphQL query that names none, exits 98, as does a request with no scripted answer. Every call's
/// arguments are kept, one per line, in the order they came.
/// </summary>
internal sealed class FakeGitHub(string state)
{
    /// <summary>The answer file for a request kind and page: "metadata", "heads", "own" or "other"; "first" or a cursor.</summary>
    public void Answer(string kind, string page, JsonNode body, int exit = 0) =>
        AnswerBytes(kind, page, Encoding.UTF8.GetBytes(body.ToJsonString()), exit);

    /// <summary>An answer of exactly these bytes, which need not be JSON or UTF-8.</summary>
    public void AnswerBytes(string kind, string page, byte[] body, int exit = 0)
    {
        File.WriteAllBytes(Path.Combine(state, $"{kind}-{page}.json"), body);
        if (exit != 0)
            File.WriteAllText(Path.Combine(state, $"{kind}-{page}.exit"), exit.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>The repository GitHub is asked about, and the branch whose <c>refs/heads/</c> ref the GraphQL queries must name.</summary>
    public void Target(string slug, string branch)
    {
        File.WriteAllText(Path.Combine(state, "slug"), slug + "\n");
        File.WriteAllText(Path.Combine(state, "ref"), branch + "\n");
    }

    /// <summary>The REST repository object GitHub documents: node_id, full_name, visibility, private, fork, forks_count.</summary>
    public void Repository(string slug, string visibility = "public", bool fork = false, int forks = 0, string id = "R_fake")
    {
        File.WriteAllText(Path.Combine(state, "slug"), slug + "\n");
        Answer("metadata", "first", new JsonObject
        {
            ["node_id"] = id, ["full_name"] = slug, ["visibility"] = visibility,
            ["private"] = visibility != "public", ["fork"] = fork, ["forks_count"] = forks,
        });
    }

    /// <summary>
    /// A public repository whose branch <paramref name="branch"/> sits at <paramref name="oid"/>, or is
    /// absent when it is null, and in which no pull request is open: one empty page of each listing.
    /// </summary>
    public void NoOpenPullRequests(string slug, string branch, string? oid, string id = "R_fake")
    {
        Repository(slug, id: id);
        Target(slug, branch);
        Answer("heads", "first", Listing(id, slug, branch, oid, associated: true, Page([], 0, null, hasNext: false)));
        Answer("own", "first", Listing(id, slug, branch, oid, associated: false, Page([], 0, null, hasNext: false)));
    }

    /// <summary>
    /// Holds the answer for a request kind and page until <see cref="Release"/>, once: the first call
    /// for it writes its process id and waits on a FIFO; later calls answer at once.
    /// </summary>
    public void Block(string kind, string page) => NativeFiles.Fifo(Path.Combine(state, $"{kind}-{page}.fifo"));

    /// <summary>The process id of the call held by <see cref="Block"/>, once it is waiting; else null.</summary>
    public int? Held(string kind, string page)
    {
        var file = Path.Combine(state, $"{kind}-{page}.pid");
        return File.Exists(file) && int.TryParse(File.ReadAllText(file).Trim(), out var pid) ? pid : null;
    }

    /// <summary>
    /// Lets the held call answer. The FIFO is opened for reading and writing, which never waits for
    /// a reader, so a release after the call was killed returns at once instead of hanging the row.
    /// </summary>
    public void Release(string kind, string page)
    {
        using var fifo = new FileStream(Path.Combine(state, $"{kind}-{page}.fifo"), FileMode.Open, FileAccess.ReadWrite);
        fifo.Write("go\n"u8);
    }

    /// <summary>Where a live answer puts the ref's commit, as GitHub's <c>target.oid</c>.</summary>
    public const string LiveOid = "@LIVE_OID@";

    /// <summary>
    /// From now on GitHub's listings describe the ref the fake ssh serves, as GitHub describes its own
    /// repository: while the served repository holds <c>refs/heads/&lt;ref&gt;</c>, a listing is its
    /// scripted answer with <see cref="LiveOid"/> replaced by the ref's commit; once it does not, the
    /// listing is the answer <see cref="AnswerAbsent"/> scripted. A deleted, moved or recreated ref is
    /// seen at once, with no answer rewritten.
    /// </summary>
    public void Live() => File.WriteAllText(Path.Combine(state, "live"), "");

    /// <summary>The live answer for a request kind and page while the served repository has no such ref.</summary>
    public void AnswerAbsent(string kind, string page, JsonNode body) =>
        File.WriteAllText(Path.Combine(state, $"{kind}-{page}.absent.json"), body.ToJsonString());

    /// <summary>
    /// From GitHub's <paramref name="nth"/> answer to this request kind and page on, it answers
    /// <paramref name="body"/>: GitHub changed between two reads of the same thing.
    /// </summary>
    public void AnswerFrom(string kind, string page, int nth, JsonNode body) =>
        File.WriteAllText(Path.Combine(state, $"{kind}-{page}.at-{nth}.json"), body.ToJsonString());

    /// <summary>How many times GitHub has been asked this request kind and page.</summary>
    public int Served(string kind, string page)
    {
        var file = Path.Combine(state, $"{kind}-{page}.served");
        return File.Exists(file) ? int.Parse(File.ReadAllText(file).Trim(), System.Globalization.CultureInfo.InvariantCulture) : 0;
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
        slug=
        ref=
        if [ -f "$state/slug" ]; then read -r slug < "$state/slug"; fi
        if [ -f "$state/ref" ]; then read -r ref < "$state/ref"; fi
        kind=other
        page=first
        outside=
        owner=
        name=
        qualified=
        for arg in "$@"; do
          printf '%s\n' "$arg" >> "$state/call-$n.args"
          case "$arg" in
            repos/*) kind=metadata; if [ -n "$slug" ] && [ "$arg" != "repos/$slug" ]; then outside=$arg; fi ;;
            query=*associatedPullRequests*) kind=heads ;;
            query=*pullRequests*) if [ "$kind" != heads ]; then kind=own; fi ;;
            owner=*) owner=${arg#owner=} ;;
            name=*) name=${arg#name=} ;;
            qualifiedName=*) qualified=${arg#qualifiedName=} ;;
            endCursor=null) page=first ;;
            endCursor=*) page=${arg#endCursor=} ;;
          esac
        done
        case "$kind" in
          heads|own)
            if [ -n "$slug" ] && [ "$owner/$name" != "$slug" ]; then outside="owner=$owner name=$name"; fi
            if [ -n "$ref" ] && [ "$qualified" != "refs/heads/$ref" ]; then outside="qualifiedName=$qualified"; fi ;;
        esac
        if [ -n "$outside" ]; then echo "fake gh: not the scripted repository or ref: $outside" >&2; exit 98; fi
        case "$page" in
          */*|.*|'') echo "fake gh: refused page $page" >&2; exit 98 ;;
        esac
        answer=$state/$kind-$page
        served=0
        if [ -f "$answer.served" ]; then read -r served < "$answer.served"; fi
        served=$((served + 1))
        printf '%s\n' "$served" > "$answer.served"
        if [ -f "$answer.at-$served.json" ]; then
          while IFS= read -r line || [ -n "$line" ]; do printf '%s\n' "$line"; done < "$answer.at-$served.json" > "$answer.json"
        fi
        file=$answer.json
        oid=
        if [ -f "$state/live" ]; then
          case "$kind" in
            heads|own)
              if [ -z "$slug" ] || [ -z "$ref" ]; then echo "fake gh: live answers need a scripted repository and ref" >&2; exit 98; fi
              served_repo=$state/../remotes/github.com/$slug.git
              if [ ! -d "$served_repo" ]; then echo "fake gh: no served repository for $slug" >&2; exit 98; fi
              oid=$(git --git-dir="$served_repo" rev-parse -q --verify "refs/heads/$ref")
              if [ -z "$oid" ]; then file=$answer.absent.json; fi ;;
          esac
        fi
        if [ ! -f "$file" ]; then echo "fake gh: no scripted answer for $kind $page" >&2; exit 98; fi
        if [ -p "$answer.fifo" ] && [ ! -f "$answer.waited" ]; then
          : > "$answer.waited"
          printf '%s\n' "$$" > "$answer.pid"
          read -r go < "$answer.fifo"
        fi
        if [ -n "$oid" ]; then
          while IFS= read -r line || [ -n "$line" ]; do
            case "$line" in *@LIVE_OID@*) line=${line%%@LIVE_OID@*}$oid${line#*@LIVE_OID@} ;; esac
            printf '%s\n' "$line"
          done < "$file"
        else
          while IFS= read -r line || [ -n "$line" ]; do printf '%s\n' "$line"; done < "$file"
        fi
        code=0
        if [ -f "$answer.exit" ]; then read -r code < "$answer.exit"; fi
        exit "$code"
        """;
}
