namespace DynaDocs.Services;

using System.Text.RegularExpressions;

internal static partial class PrCallScanner
{
    private const int MaxDepth = 8;

    private static readonly HashSet<string> PrVerbs = new(StringComparer.OrdinalIgnoreCase) { "create", "new", "ready" };

    private static readonly Options RepoOptions = new(new() { ['R'] = "repo" }, ["repo"]);

    private static readonly Options PrOptions = new(
        new()
        {
            ['t'] = "title", ['b'] = "body", ['B'] = "base", ['F'] = "body-file", ['l'] = "label", ['a'] = "assignee",
            ['r'] = "reviewer", ['m'] = "milestone", ['p'] = "project", ['T'] = "template", ['H'] = "head", ['R'] = "repo",
        },
        ["title", "body", "base", "body-file", "label", "assignee", "reviewer", "milestone", "project", "template",
         "head", "repo", "recover", "attach"]);

    private static readonly Options ApiOptions = new(
        new() { ['X'] = "method", ['H'] = "header", ['f'] = "field", ['F'] = "field", ['q'] = "jq", ['t'] = "template", ['p'] = "preview" },
        ["method", "header", "raw-field", "field", "hostname", "input", "jq", "template", "cache", "preview"]);

    private sealed record Options(Dictionary<char, string> Short, HashSet<string> Long);

    private readonly record struct Option(string Name, string Value, int Word);

    public static List<PrCall> Find(string command, ShellDialect dialect = ShellDialect.Unknown, string? inheritedRepo = null) =>
        Scan(command, dialect, NonEmpty(inheritedRepo), 0);

    public static List<PrCall> FindInArgv(IReadOnlyList<string> argv, string? inheritedRepo = null)
    {
        if (argv.Count == 0)
            return [];
        if (CommandPosition.Envelope(argv) is { } envelope)
            return Find(envelope.Text, envelope.Dialect, inheritedRepo);
        if (Match(argv, NonEmpty(inheritedRepo), 0) is { } call)
            return [call];

        var program = CommandPosition.ProgramName(argv[0]);
        return program != "gh" && argv.Skip(1).Any(word => Scan(word, ShellDialect.Unknown, null, 1).Count > 0)
            ? [new PrCall(null, Wrapper: program)]
            : [];
    }

    private static List<PrCall> Scan(string text, ShellDialect dialect, string? inheritedRepo, int depth)
    {
        var line = GhPlaceholderRegex().Replace(text, ":$1");
        var readings = Readings(dialect, line)
            .Select(posix => Calls(ShellReader.Read(line, posix), inheritedRepo, depth))
            .ToList();

        var named = readings.SelectMany(calls => calls).Where(call => call.Branch != null).Select(InNoFolder).ToList();
        return [.. readings
            .SelectMany(calls => named.All(calls.Select(InNoFolder).Contains) ? calls : calls.Where(call => call.Branch != null || call.Wrapper != null))
            .Distinct()];
    }

    private static PrCall InNoFolder(PrCall call) => call with { Directory = null };

    private static List<PrCall> Calls(ShellReader.Reading reading, string? inheritedRepo, int depth)
    {
        List<PrCall> calls =
        [
            .. reading.Commands.Select(command => Match(command.Words, inheritedRepo, depth)).OfType<PrCall>(),
            .. reading.Substitutions.SelectMany(text => Scan(text, ShellDialect.Posix, inheritedRepo, depth + 1)),
        ];
        return reading.Failed && (calls.Count > 0 || (reading.Source.Children.Count > 0 && HiderWordRegex().IsMatch(reading.Source.Text)))
            ? [new PrCall(null, Wrapper: "unreadable shell syntax")]
            : calls;
    }

    private static bool[] Readings(ShellDialect dialect, string line) => dialect switch
    {
        ShellDialect.PowerShell => [false],
        ShellDialect.Posix when !PowerShellSyntaxRegex().IsMatch(line) => [true],
        _ => [true, false],
    };

    private static PrCall? Match(IReadOnlyList<string> words, string? inheritedRepo, int depth)
    {
        List<(string Name, string Value)> assignments = [];
        var at = CommandPosition.Skip(words, assignments);
        if (at >= words.Count)
            return null;

        var program = CommandPosition.ProgramName(words[at]);
        var rest = words.Skip(at + 1).ToList();
        if (program == "gh")
            return GhCall(rest, GhRepo(assignments, inheritedRepo)) is { } call
                ? call with { Directory = EnvDirectory([.. words.Take(at)]) }
                : null;

        return CommandPosition.ScriptOf(program, rest) is { } script && Wraps(script, depth)
            ? new PrCall(null, Wrapper: program)
            : null;
    }

    private static string? EnvDirectory(List<string> beforeGh) => beforeGh switch
    {
        [var env, "-C" or "--chdir", var directory] when CommandPosition.ProgramName(env) == "env" => directory,
        [var env, var option] when CommandPosition.ProgramName(env) == "env"
            && option.StartsWith("--chdir=", StringComparison.Ordinal) => option["--chdir=".Length..],
        _ => null,
    };

    private static string? GhRepo(List<(string Name, string Value)> changes, string? inheritedRepo) =>
        changes.Aggregate(inheritedRepo, (repo, change) => change.Name switch
        {
            "GH_REPO" => NonEmpty(change.Value),
            CommandPosition.AllVariables => null,
            _ => repo,
        });

    private static bool Wraps(ShellScript script, int depth) =>
        script.Encoded || depth >= MaxDepth || Scan(script.Text, script.Dialect, null, depth + 1).Count > 0;

    private static PrCall? GhCall(List<string> rest, string? envRepo)
    {
        var sub = GhSubcommand(rest, "pr", "api");
        if (sub < 0)
            return null;

        var args = rest[(sub + 1)..];
        if (!rest[sub].Equals("pr", StringComparison.OrdinalIgnoreCase))
            return ApiCall(args, envRepo);
        return PrVerbCall(args, Values(Parse(rest[..sub], RepoOptions).Options, "repo").LastOrDefault() ?? envRepo);
    }

    private static int GhSubcommand(List<string> rest, params string[] names)
    {
        var sub = rest.FindIndex(w => names.Any(name => w.Equals(name, StringComparison.OrdinalIgnoreCase)));
        return sub < 0 || Enumerable.Range(0, sub).Any(i => !IsFlag(rest[i]) && (i == 0 || !IsFlag(rest[i - 1]))) ? -1 : sub;
    }

    private static PrCall? PrVerbCall(List<string> args, string? repo)
    {
        var parsed = Parse(args, PrOptions);
        var verb = parsed.Positionals.FirstOrDefault();
        if (verb == null || !PrVerbs.Contains(verb) || parsed.Help)
            return null;

        repo = Values(parsed.Options, "repo").LastOrDefault() ?? repo;
        verb = verb.ToLowerInvariant();
        if (verb == "ready")
            return ReadyCall(parsed.Positionals.ElementAtOrDefault(1), repo);

        var head = Values(parsed.Options, "head").LastOrDefault();
        return head == null ? new PrCall(repo) : new PrCall(repo, BranchOf(head), $"gh pr {verb} --head {head}");
    }

    private static PrCall ReadyCall(string? target, string? repo)
    {
        if (target != null && PrUrlRegex().Match(target) is { Success: true } url)
            return new PrCall($"{url.Groups["host"].Value}/{url.Groups["owner"].Value}/{url.Groups["repo"].Value}");
        return target == null || target.All(char.IsAsciiDigit) || target.Contains("://")
            ? new PrCall(repo)
            : new PrCall(repo, BranchOf(target), $"gh pr ready {target}");
    }

    private static PrCall? ApiCall(List<string> args, string? envRepo)
    {
        var parsed = Parse(args, ApiOptions);
        var endpoint = parsed.Positionals.FirstOrDefault();
        if (endpoint == null)
            return null;

        var fields = parsed.Options.Where(o => o.Name is "field" or "raw-field").Select(o => o.Value).ToList();
        if (GraphQlEndpointRegex().IsMatch(endpoint))
            return fields.Any(f => GraphQlPrMutationRegex().IsMatch(f)) ? new PrCall(null) : null;

        var pulls = RestPullsRegex().Match(endpoint);
        var sendsBody = fields.Count > 0 || Values(parsed.Options, "input").Any();
        var method = Values(parsed.Options, "method").LastOrDefault() ?? (sendsBody ? "POST" : "GET");
        if (!pulls.Success || !method.Equals("POST", StringComparison.OrdinalIgnoreCase))
            return null;

        var repo = pulls.Groups["owner"].Value == ":owner" && pulls.Groups["repo"].Value == ":repo"
            ? envRepo
            : EndpointRepo(pulls, Values(parsed.Options, "hostname").LastOrDefault());
        if (repo != null && envRepo != null)
            repo = InRepository(repo, envRepo);
        var head = fields.LastOrDefault(f => f.StartsWith("head=", StringComparison.Ordinal))?["head=".Length..];
        return head is null or ":branch" ? new PrCall(repo) : new PrCall(repo, BranchOf(head), $"gh api {endpoint} head={head}");
    }

    private static string EndpointRepo(Match pulls, string? hostname)
    {
        var host = pulls.Groups["host"].Success ? pulls.Groups["host"].Value : hostname;
        if (string.Equals(host, "api.github.com", StringComparison.OrdinalIgnoreCase))
            host = "github.com";
        var repo = $"{pulls.Groups["owner"].Value}/{pulls.Groups["repo"].Value}";
        return host == null ? repo : $"{host}/{repo}";
    }

    public static string InRepository(string repo, string current)
    {
        if (RepoParts(repo) is not { } call || (call.Owner != ":owner" && call.Name != ":repo") || RepoParts(current) is not { } here)
            return repo;
        var prefix = call.Prefix.Length > 0 ? call.Prefix : here.Prefix;
        return $"{prefix}{(call.Owner == ":owner" ? here.Owner : call.Owner)}/{(call.Name == ":repo" ? here.Name : call.Name)}";
    }

    private static (string Prefix, string Owner, string Name)? RepoParts(string repo)
    {
        var text = repo.Trim().TrimEnd('/');
        if (text.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
            text = text[..^4];
        var slash = text.LastIndexOf('/');
        if (slash <= 0)
            return null;
        var start = text.LastIndexOf('/', slash - 1) + 1;
        var colon = text.LastIndexOf(':', slash - 1, slash - start);
        if (colon > start)
            start = colon + 1;
        return (text[..start], text[start..slash], text[(slash + 1)..]);
    }

    private static string BranchOf(string head) => head[(head.IndexOf(':') + 1)..];

    private static string? NonEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static bool IsFlag(string word) => word.Length > 1 && word[0] == '-';

    private static (List<Option> Options, List<string> Positionals, bool Help) Parse(List<string> words, Options options)
    {
        List<Option> values = [];
        List<string> positionals = [];
        var help = false;
        for (var i = 0; i < words.Count; i++)
        {
            var word = words[i];
            if (word == "--")
            {
                positionals.AddRange(words.Skip(i + 1));
                break;
            }

            help |= word is "--help" or "-h";
            if (word.StartsWith("--", StringComparison.Ordinal) && word.Length > 2)
                ReadLongOption(words, ref i, options, values);
            else if (IsFlag(word))
                ReadShortFlags(words, ref i, options, values);
            else
                positionals.Add(word);
        }
        return (values, positionals, help);
    }

    private static void ReadLongOption(List<string> words, ref int i, Options options, List<Option> values)
    {
        var word = words[i];
        var eq = word.IndexOf('=');
        var name = eq > 0 ? word[2..eq] : word[2..];
        if (!options.Long.Contains(name))
            return;
        var value = eq > 0 ? word[(eq + 1)..] : Next(words, ref i);
        values.Add(new Option(name, value, i));
    }

    private static void ReadShortFlags(List<string> words, ref int i, Options options, List<Option> values)
    {
        var word = words[i];
        for (var j = 1; j < word.Length; j++)
        {
            if (!options.Short.TryGetValue(word[j], out var name))
                continue;
            var value = j + 1 < word.Length ? word[(j + 1)..].TrimStart('=') : Next(words, ref i);
            values.Add(new Option(name, value, i));
            return;
        }
    }

    private static string Next(List<string> words, ref int i) => ++i < words.Count ? words[i] : "";

    private static IEnumerable<string> Values(List<Option> options, string name) =>
        options.Where(o => o.Name == name).Select(o => o.Value);

    [GeneratedRegex(@"\b(?:gh|pwsh|powershell)\b", RegexOptions.IgnoreCase)]
    private static partial Regex HiderWordRegex();

    [GeneratedRegex(@"\{(owner|repo|branch)\}")]
    private static partial Regex GhPlaceholderRegex();

    [GeneratedRegex(@"^(?:https?://(?<host>[^/]+)(?:/api/v3)?)?/?repos/(?<owner>[^/]+)/(?<repo>[^/?]+)/pulls/?(?:\?.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex RestPullsRegex();

    [GeneratedRegex(@"^https?://(?<host>[^/]+)/(?<owner>[^/]+)/(?<repo>[^/]+)/pull/\d+(?:[/?#].*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex PrUrlRegex();

    [GeneratedRegex(@"(?:^|/)graphql$", RegexOptions.IgnoreCase)]
    private static partial Regex GraphQlEndpointRegex();

    [GeneratedRegex(@"createPullRequest|markPullRequestReadyForReview", RegexOptions.IgnoreCase)]
    private static partial Regex GraphQlPrMutationRegex();

    [GeneratedRegex(@"`\r?$|^\s*&\s|\$env:", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex PowerShellSyntaxRegex();
}
