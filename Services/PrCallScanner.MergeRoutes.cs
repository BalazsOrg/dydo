namespace DynaDocs.Services;

using System.Text.RegularExpressions;

internal static partial class PrCallScanner
{
    private static readonly Options RepoEditOptions = new(new(), ["default-branch"]);

    private static readonly HashSet<string> GitValueOptions =
        new(StringComparer.Ordinal) { "-C", "-c", "--git-dir", "--work-tree", "--namespace", "--config-env" };

    private static readonly HashSet<string> PushValueOptions =
        new(StringComparer.Ordinal) { "-o", "--push-option", "--repo", "--receive-pack", "--exec" };

    private static readonly HashSet<string> PushEveryBranch = new(StringComparer.Ordinal) { "--all", "--branches", "--mirror" };

    public static List<MergeRoute> FindMergeRoutes(string command, string directory, ShellDialect dialect = ShellDialect.Unknown) =>
        [.. ScanRoutes(command, null, dialect, 0).Concat(ScanRoutes(command, directory, dialect, 0)).Distinct()];

    public static List<MergeRoute> FindMergeRoutesInArgv(IReadOnlyList<string> argv, string directory) =>
        CommandPosition.Envelope(argv) is { } envelope
            ? FindMergeRoutes(envelope.Text, directory, envelope.Dialect)
            : [.. RoutesOf(argv, null, 0).Concat(RoutesOf(argv, directory, 0)).Distinct()];

    private static List<MergeRoute> ScanRoutes(string text, string? directory, ShellDialect dialect, int depth)
    {
        var line = GhPlaceholderRegex().Replace(text, ":$1");
        return [.. Readings(dialect, line)
            .Select(posix => ShellReader.Read(line, posix))
            .SelectMany(reading => reading.Commands
                .SelectMany(command => RoutesOf(directory == null ? command.Words : PlainExpansion.Words(command, directory), directory, depth, command))
                .Concat(reading.Substitutions.SelectMany(substitution => ScanRoutes(substitution, directory, ShellDialect.Posix, depth + 1))))
            .Distinct()];
    }

    private static string? WrittenWord(ShellReader.Command? command, int index, string? directory)
    {
        var raw = command is { Source.Posix: true } ? command.RawWord(index) : "";
        if (!raw.Contains('\\') || ShellReader.Read(raw, posix: false).Commands is not [{ Words: [var word] }])
            return null;
        return directory == null ? word : PlainExpansion.Word(raw, posix: false, directory) ?? word;
    }

    private static List<MergeRoute> RoutesOf(IReadOnlyList<string> words, string? directory, int depth, ShellReader.Command? command = null)
    {
        Func<int, string?> written = index => WrittenWord(command, index, directory);
        if (directory == null)
            return ProgramRoutes(words, CommandPosition.Skip(words), null, depth, written);

        var move = PastEnv(words, written);
        var here = move.Folder == null ? directory : Path.Combine(directory, move.Folder);
        var routes = move.Script == null
            ? ProgramRoutes(words, move.At, here, depth, written)
            : ScriptRoutes(new ShellScript("env " + move.Script, ShellDialect.Posix), here, depth);
        return move.Folder == null
            ? routes
            : [.. new[] { move.Folder, move.AsWritten }.Distinct().SelectMany(start => routes.Select(route => InFolder(route, start!))).Distinct()];
    }

    private readonly record struct EnvMove(int At, string? Folder, string? AsWritten, string? Script);

    private static EnvMove PastEnv(IReadOnlyList<string> words, Func<int, string?> written)
    {
        var move = new EnvMove(ProgramAt(words, 0), null, null, null);
        while (move.Script == null && move.At < words.Count && CommandPosition.ProgramName(words[move.At]) == "env")
        {
            var env = EnvCall.Read(words, move.At + 1);
            if (env.Folder is { } folder)
                move = MovedTo(move, words[folder.Word][folder.Start..], written(folder.Word), folder.Start);
            move = move with { At = ProgramAt(words, env.Next), Script = env.Script };
        }
        return move;
    }

    private static int ProgramAt(IReadOnlyList<string> words, int from)
    {
        var at = CommandPosition.Skip(words, from: from, stopAtEnv: true);
        while (at < words.Count && words[at] == PlainExpansion.SubstitutedWord)
            at = CommandPosition.Skip(words, from: at + 1, stopAtEnv: true);
        return at;
    }

    private static EnvMove MovedTo(EnvMove move, string folder, string? written, int start)
    {
        var asWritten = written?.Length > start ? written[start..] : folder;
        return move with { Folder = Under(move.Folder, folder), AsWritten = Under(move.AsWritten, asWritten) };
    }

    private static MergeRoute InFolder(MergeRoute route, string folder) => route.Kind == MergeRouteKind.Push
        ? route with { Directory = Under(folder, route.Directory ?? "") }
        : route;

    private static List<MergeRoute> ProgramRoutes(IReadOnlyList<string> words, int at, string? directory, int depth, Func<int, string?> written)
    {
        if (at >= words.Count)
            return [];

        var program = CommandPosition.ProgramName(words[at]);
        var rest = words.Skip(at + 1).ToList();
        if (program == "gh")
            return GhRoute(rest) is { } route ? [route] : [];
        return program == "git"
            ? PushRoutes(rest, index => written(at + 1 + index))
            : ScriptRoutes(CommandPosition.ScriptOf(program, rest), directory, depth);
    }

    private static List<MergeRoute> ScriptRoutes(ShellScript? script, string? directory, int depth) =>
        script is { Encoded: false } && depth < MaxDepth ? ScanRoutes(script.Text, directory, script.Dialect, depth + 1) : [];

    private static MergeRoute? GhRoute(List<string> rest)
    {
        var sub = GhSubcommand(rest, "pr", "api", "repo");
        if (sub < 0)
            return null;

        var args = rest[(sub + 1)..];
        var parsed = Parse(args, rest[sub].ToLowerInvariant() switch { "pr" => PrOptions, "repo" => RepoEditOptions, _ => ApiOptions });
        var first = parsed.Positionals.FirstOrDefault();
        if (first == null || parsed.Help)
            return null;
        return rest[sub].ToLowerInvariant() switch
        {
            "pr" => first.Equals("merge", StringComparison.OrdinalIgnoreCase) ? new MergeRoute(MergeRouteKind.Merge, "gh pr merge") : null,
            "repo" => first.Equals("edit", StringComparison.OrdinalIgnoreCase) && Values(parsed.Options, "default-branch").Any()
                ? new MergeRoute(MergeRouteKind.DefaultBranchChange, "gh repo edit --default-branch")
                : null,
            _ => ApiRoute(first, parsed.Options),
        };
    }

    private static MergeRoute? ApiRoute(string endpoint, List<Option> options)
    {
        var fields = options.Where(o => o.Name is "field" or "raw-field").Select(o => o.Value).ToList();
        if (GraphQlEndpointRegex().IsMatch(endpoint))
            return fields.Select(f => GraphQlMergeMutationRegex().Match(f)).FirstOrDefault(m => m.Success) is { } mutation
                ? new MergeRoute(MergeRouteKind.Merge, $"gh api graphql {mutation.Value}")
                : null;
        if (RestMergeRegex().IsMatch(endpoint))
            return new MergeRoute(MergeRouteKind.Merge, $"gh api {endpoint}");

        var patch = "PATCH".Equals(Values(options, "method").LastOrDefault(), StringComparison.OrdinalIgnoreCase);
        return patch && RestRepoRegex().IsMatch(endpoint) && fields.Any(f => f.StartsWith("default_branch=", StringComparison.Ordinal))
            ? new MergeRoute(MergeRouteKind.DefaultBranchChange, $"gh api -X PATCH {endpoint} default_branch")
            : null;
    }

    private static List<MergeRoute> PushRoutes(List<string> rest, Func<int, string?> written)
    {
        string? directory = null, asWritten = null;
        var at = 0;
        for (; at < rest.Count && (IsFlag(rest[at]) || rest[at] == PlainExpansion.SubstitutedWord); at += GitValueOptions.Contains(rest[at]) ? 2 : 1)
        {
            if (rest[at] == "-C" && at + 1 < rest.Count)
            {
                directory = Under(directory, rest[at + 1]);
                asWritten = Under(asWritten, written(at + 1) ?? rest[at + 1]);
            }
        }
        if (at >= rest.Count || rest[at] != "push")
            return [];

        var (operands, flags) = PushWords(rest[(at + 1)..]);
        var form = string.Join(' ', rest[at..].Prepend("git")).Replace(PlainExpansion.SubstitutedWord, "$(...)", StringComparison.Ordinal);
        List<string> destinations = operands.Count > 1 ? [.. operands.Skip(1).Select(Destination)] : [MergeRoute.Upstream];
        if (flags.Overlaps(PushEveryBranch))
            destinations = ["*"];
        else if (flags.Contains("--tags") && operands.Count < 2)
            destinations = [];
        return [.. new[] { directory, asWritten }.Distinct()
            .SelectMany(tree => destinations.Select(destination => new MergeRoute(MergeRouteKind.Push, form, destination, tree)))];
    }

    private static string Under(string? directory, string tree) => directory == null ? tree : Path.Combine(directory, tree);

    private static (List<string> Operands, HashSet<string> Flags) PushWords(List<string> words)
    {
        List<string> operands = [];
        HashSet<string> flags = new(StringComparer.Ordinal);
        for (var i = 0; i < words.Count; i++)
        {
            if (words[i] == "--")
            {
                operands.AddRange(words.Skip(i + 1));
                break;
            }
            if (!IsFlag(words[i]))
                operands.Add(words[i]);
            else if (flags.Add(words[i]) && PushValueOptions.Contains(words[i]))
                i++;
        }
        return (operands, flags);
    }

    private static string Destination(string refspec)
    {
        var known = refspec == PlainExpansion.SubstitutedWord ? refspec : refspec.Replace(PlainExpansion.SubstitutedWord, "", StringComparison.Ordinal);
        var spec = known.TrimStart('+');
        var name = spec[(spec.IndexOf(':') + 1)..];
        if (name == "@")
            return MergeRoute.CurrentBranch;
        return name.StartsWith("refs/heads/", StringComparison.Ordinal) ? name["refs/heads/".Length..] : name;
    }

    [GeneratedRegex(@"mergePullRequest|enablePullRequestAutoMerge|mergeBranch", RegexOptions.IgnoreCase)]
    private static partial Regex GraphQlMergeMutationRegex();

    [GeneratedRegex(@"^(?:https?://[^/]+(?:/api/v3)?)?/?repos/[^/]+/[^/]+/(?:pulls/[^/]+/merge(?:-async)?|merges)/?(?:\?.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex RestMergeRegex();

    [GeneratedRegex(@"^(?:https?://[^/]+(?:/api/v3)?)?/?repos/[^/]+/[^/?]+/?(?:\?.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex RestRepoRegex();
}
