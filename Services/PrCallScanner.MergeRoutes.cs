namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>
/// The routes around <c>dydo merge</c> a command line takes (DYD-425, DR 061 decision 7), read with
/// the PR calls' rules: the same shell readings, command position, substitutions and data a command
/// only reads; a bash push's git -C tree is also taken as written, so a Windows path names its tree
/// (DYD-739). A line is read twice, and a route counts when either reading finds it (DYD-4377): once as written, with
/// every substitution left out and env's folder ignored, and once with the home and the current folder filled in as
/// its shell does, every substitution kept as an unknown (<see cref="PlainExpansion"/>) and env followed
/// (<see cref="EnvCall"/>). So nothing the second cannot read hides a route from the first. A route is
/// <c>gh pr merge</c>; <c>gh api</c> on <c>pulls/N/merge</c>, <c>pulls/N/merge-async</c> or <c>merges</c>, as path or
/// URL, whatever the method; <c>gh api graphql</c> with a field naming mergePullRequest, enablePullRequestAutoMerge or mergeBranch;
/// <c>gh repo edit --default-branch</c>, or a <c>gh api</c> PATCH of <c>repos/OWNER/REPO</c> with a
/// default_branch field; and every <c>git push</c>, one route per branch it updates. A wrapper's
/// command string is read the same way and its routes are the line's; another program's arguments,
/// in a shell line or a bare argv array alike, are data. An encoded command or nesting past the limit is left to the PR check, which
/// refuses it unread in a git tree. A GraphQL query or API body read from a file or stdin is not read.
/// </summary>
internal static partial class PrCallScanner
{
    private static readonly Options RepoEditOptions = new(new(), ["default-branch"]);

    // git's own options that take the next word as their value.
    private static readonly HashSet<string> GitValueOptions =
        new(StringComparer.Ordinal) { "-C", "-c", "--git-dir", "--work-tree", "--namespace", "--config-env" };

    // git push's options that take the next word as their value.
    private static readonly HashSet<string> PushValueOptions =
        new(StringComparer.Ordinal) { "-o", "--push-option", "--repo", "--receive-pack", "--exec" };

    private static readonly HashSet<string> PushEveryBranch = new(StringComparer.Ordinal) { "--all", "--branches", "--mirror" };

    /// <summary>The merge routes <paramref name="command"/> takes when <paramref name="dialect"/> runs it in <paramref name="directory"/>.</summary>
    public static List<MergeRoute> FindMergeRoutes(string command, string directory, ShellDialect dialect = ShellDialect.Unknown) =>
        BothReadings(command, ScanRoutes(command, null, dialect, 0), ScanRoutes(command, directory, dialect, 0));

    /// <summary>
    /// The merge routes an argv array takes: Codex's shell envelope runs its script as a direct line,
    /// and any other array runs as one command, its program's arguments data unless it is a wrapper,
    /// as a shell would read the same words. (The PR check's bare-argv rule is stricter; see FindInArgv.)
    /// </summary>
    public static List<MergeRoute> FindMergeRoutesInArgv(IReadOnlyList<string> argv, string directory) =>
        CommandPosition.Envelope(argv) is { } envelope
            ? FindMergeRoutes(envelope.Text, directory, envelope.Dialect)
            : BothReadings(string.Join(' ', argv), RoutesOf(argv, null, 0), RoutesOf(argv, directory, 0));

    // The first reading takes a push for one from the call's own folder. That is wrong only where env surely moves every
    // push of the line elsewhere, each of its words is known and no cd moves it again: then the first keeps just the
    // branches a push names.
    private static List<MergeRoute> BothReadings(string line, List<MergeRoute> asWritten, List<MergeRoute> filled)
    {
        var pushes = filled.Where(route => route.Kind == MergeRouteKind.Push).ToList();
        var elsewhere = pushes.Count > 0 && pushes.All(push => push is { Moved: true, Unknown: false }) && !ChangesFolderRegex().IsMatch(line);
        return [.. asWritten
            .Where(route => !elsewhere || route.Destination is not (MergeRoute.CurrentBranch or MergeRoute.Upstream))
            .Concat(filled).Distinct()];
    }

    // The routes of text run in directory, filled in; with no directory, as written.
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

    // Bash drops an unquoted backslash, so its word for git -C C:\Users\wt is C:Userswt, a tree that
    // does not exist; the word as written names the tree the agent meant (DYD-739). Only a -C word of
    // a push bash runs is taken as written, so an escaped quote or a continued line stays bash's.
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
        // env reads what -S splits as its own words, options first.
        var routes = move.Script == null
            ? ProgramRoutes(words, move.At, here, depth, written)
            : ScriptRoutes(new ShellScript("env " + move.Script, ShellDialect.Posix), here, depth);
        return move.Folder == null
            ? routes
            : [.. new[] { move.Folder, move.AsWritten }.Distinct().SelectMany(start => routes.Select(route => InFolder(route, start!))).Distinct()];
    }

    // Where the envs in front of a program leave it: at which word, in which folder (as read and as written, null for the
    // call's own), and the string the last one splits.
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

    // The program or env from from on. A substitution that stands alone there may print nothing, and then it is no word.
    private static int ProgramAt(IReadOnlyList<string> words, int from)
    {
        var at = CommandPosition.Skip(words, from: from, stopAtEnv: true);
        while (at < words.Count && words[at] == PlainExpansion.SubstitutedWord)
            at = CommandPosition.Skip(words, from: at + 1, stopAtEnv: true);
        return at;
    }

    // Each env names its folder from the one before.
    private static EnvMove MovedTo(EnvMove move, string folder, string? written, int start)
    {
        var asWritten = written?.Length > start ? written[start..] : folder;
        return move with { Folder = Under(move.Folder, folder), AsWritten = Under(move.AsWritten, asWritten) };
    }

    // A folder that another variable or a substitution names is not there as written, so it settles nothing, and the
    // first reading keeps its say.
    private static MergeRoute InFolder(MergeRoute route, string folder) => route.Kind == MergeRouteKind.Push
        ? route with { Directory = Under(folder, route.Directory ?? ""), Moved = !folder.Contains('$') && !folder.Contains(PlainExpansion.Substituted) }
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

    // git's own options, then push: its first operand is the remote and the rest are refspecs. With
    // none, a push updates the upstream; --all, --branches and --mirror update every branch; --tags alone
    // none. Each -C tree is taken as bash reads it and as written, one route per distinct tree.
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
        var unknown = rest.Any(word => word.Contains(PlainExpansion.Substituted));
        var form = string.Join(' ', rest[at..].Prepend("git")).Replace(PlainExpansion.SubstitutedWord, "$(...)", StringComparison.Ordinal);
        List<string> destinations = operands.Count > 1 ? [.. operands.Skip(1).Select(Destination)] : [MergeRoute.Upstream];
        if (flags.Overlaps(PushEveryBranch))
            destinations = ["*"];
        else if (flags.Contains("--tags") && operands.Count < 2)
            destinations = [];
        return [.. new[] { directory, asWritten }.Distinct()
            .SelectMany(tree => destinations.Select(destination => new MergeRoute(MergeRouteKind.Push, form, destination, tree, Unknown: unknown)))];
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

    // The branch a refspec updates: dst of [+]src:dst, else src itself; @ is HEAD, and refs/heads/ is dropped.
    private static string Destination(string refspec)
    {
        // What a substitution adds to a written name is left out, as in the first reading; one alone names no branch.
        var known = refspec == PlainExpansion.SubstitutedWord ? refspec : refspec.Replace(PlainExpansion.SubstitutedWord, "", StringComparison.Ordinal);
        var spec = known.TrimStart('+');
        var name = spec[(spec.IndexOf(':') + 1)..];
        if (name == "@")
            return MergeRoute.CurrentBranch;
        return name.StartsWith("refs/heads/", StringComparison.Ordinal) ? name["refs/heads/".Length..] : name;
    }

    [GeneratedRegex(@"(?<![-\w./])(?:cd|chdir|pushd|popd|Push-Location|Pop-Location|Set-Location|sl)(?![-\w./=])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ChangesFolderRegex();

    [GeneratedRegex(@"mergePullRequest|enablePullRequestAutoMerge|mergeBranch", RegexOptions.IgnoreCase)]
    private static partial Regex GraphQlMergeMutationRegex();

    [GeneratedRegex(@"^(?:https?://[^/]+(?:/api/v3)?)?/?repos/[^/]+/[^/]+/(?:pulls/[^/]+/merge(?:-async)?|merges)/?(?:\?.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex RestMergeRegex();

    [GeneratedRegex(@"^(?:https?://[^/]+(?:/api/v3)?)?/?repos/[^/]+/[^/?]+/?(?:\?.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex RestRepoRegex();
}
