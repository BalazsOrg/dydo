namespace DynaDocs.Tests.Integration.Archive;

using System.Text;
using System.Text.Json.Nodes;

internal sealed class FakeGitHub(string state)
{
    public void Answer(string kind, string page, JsonNode body, int exit = 0) =>
        AnswerBytes(kind, page, Encoding.UTF8.GetBytes(body.ToJsonString()), exit);

    public void AnswerBytes(string kind, string page, byte[] body, int exit = 0)
    {
        File.WriteAllBytes(Path.Combine(state, $"{kind}-{page}.json"), body);
        if (exit != 0)
            File.WriteAllText(Path.Combine(state, $"{kind}-{page}.exit"), exit.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    public void Target(string slug, string branch)
    {
        File.WriteAllText(Path.Combine(state, "slug"), slug + "\n");
        File.WriteAllText(Path.Combine(state, "ref"), branch + "\n");
    }

    public void Repository(string slug, string visibility = "public", bool fork = false, int forks = 0, string id = "R_fake")
    {
        File.WriteAllText(Path.Combine(state, "slug"), slug + "\n");
        Answer("metadata", "first", new JsonObject
        {
            ["node_id"] = id, ["full_name"] = slug, ["visibility"] = visibility,
            ["private"] = visibility != "public", ["fork"] = fork, ["forks_count"] = forks,
        });
    }

    public void NoOpenPullRequests(string slug, string branch, string? oid, string id = "R_fake")
    {
        Repository(slug, id: id);
        Target(slug, branch);
        Answer("heads", "first", Listing(id, slug, branch, oid, associated: true, Page([], 0, null, hasNext: false)));
        Answer("own", "first", Listing(id, slug, branch, oid, associated: false, Page([], 0, null, hasNext: false)));
    }

    public void Block(string kind, string page) => NativeFiles.Fifo(Path.Combine(state, $"{kind}-{page}.fifo"));

    public int? Held(string kind, string page)
    {
        var file = Path.Combine(state, $"{kind}-{page}.pid");
        return File.Exists(file) && int.TryParse(File.ReadAllText(file).Trim(), out var pid) ? pid : null;
    }

    public void Release(string kind, string page)
    {
        using var fifo = new FileStream(Path.Combine(state, $"{kind}-{page}.fifo"), FileMode.Open, FileAccess.ReadWrite);
        fifo.Write("go\n"u8);
    }

    public const string LiveOid = "@LIVE_OID@";

    public void Live() => File.WriteAllText(Path.Combine(state, "live"), "");

    public void AnswerAbsent(string kind, string page, JsonNode body) =>
        File.WriteAllText(Path.Combine(state, $"{kind}-{page}.absent.json"), body.ToJsonString());

    public void AnswerFrom(string kind, string page, int nth, JsonNode body) =>
        File.WriteAllText(Path.Combine(state, $"{kind}-{page}.at-{nth}.json"), body.ToJsonString());

    public int Served(string kind, string page)
    {
        var file = Path.Combine(state, $"{kind}-{page}.served");
        return File.Exists(file) ? int.Parse(File.ReadAllText(file).Trim(), System.Globalization.CultureInfo.InvariantCulture) : 0;
    }

    public static JsonObject Page(JsonArray nodes, int total, string? endCursor, bool hasNext) => new()
    {
        ["totalCount"] = total,
        ["pageInfo"] = new JsonObject { ["hasNextPage"] = hasNext, ["endCursor"] = endCursor },
        ["nodes"] = nodes,
    };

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

    public IReadOnlyList<string[]> Calls()
    {
        var count = Path.Combine(state, "count");
        if (!File.Exists(count))
            return [];
        var calls = int.Parse(File.ReadAllText(count).Trim(), System.Globalization.CultureInfo.InvariantCulture);
        return [.. Enumerable.Range(1, calls).Select(n => Path.Combine(state, $"call-{n}.args"))
            .Select(file => File.Exists(file) ? File.ReadAllLines(file) : [])];
    }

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
