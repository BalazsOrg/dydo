namespace DynaDocs.Services;

/// <summary>What a staging git call is: a <c>git add</c> (or <c>git stage</c>) or a <c>git commit</c>.</summary>
internal enum GitStagingKind { Add, Commit }

/// <summary>
/// One <c>git add</c> or <c>git commit</c> a command line makes (DYD-1852). <see cref="Directory"/> is
/// the tree git -C names, relative to the call's directory, or null. <see cref="Pathspecs"/> are the
/// paths it names, as written; <see cref="PathspecFile"/> is a <c>--pathspec-from-file</c> operand,
/// NUL-separated when <see cref="PathspecFileNul"/>. A commit's <see cref="All"/> is -a or --all, its
/// <see cref="Include"/> -i or --include; an add's <see cref="Untracked"/> is false for -u, which
/// stages tracked files only. An add of -A or -u with no paths names the whole tree, <c>:/</c>.
/// <see cref="Force"/> is an add's -f; <see cref="Interactive"/> is a call whose selection a person
/// makes at the terminal (an add's -p, -i or -e, a commit's -p or --interactive).
/// </summary>
internal sealed record GitStagingCall(GitStagingKind Kind, string? Directory, IReadOnlyList<string> Pathspecs,
    bool All = false, bool Include = false, bool Untracked = true, string? PathspecFile = null, bool PathspecFileNul = false,
    bool Force = false, bool Interactive = false)
{
    /// <summary>Whether the call names its paths, by operand or by file.</summary>
    public bool NamesPaths => Pathspecs.Count > 0 || PathspecFile != null;

    /// <summary>A value key: records compare lists by reference, so readings merge on this.</summary>
    public string Key => $"{Kind}\0{Directory}\0{All}\0{Include}\0{Untracked}\0{PathspecFile}\0{PathspecFileNul}\0{Force}\0{Interactive}\0{string.Join('\0', Pathspecs)}";
}

/// <summary>
/// The <c>git add</c> and <c>git commit</c> calls a command line makes, in line order, read with the
/// merge routes' rules: the same shell readings, command position, substitutions and wrappers; another
/// program's arguments are data. A call that repeats is kept each time it runs.
/// </summary>
internal static partial class PrCallScanner
{
    private const string PathspecFromFile = "pathspec-from-file";

    // Long options that take the next word as their value, without their dashes: git commit's and git add's.
    private static readonly HashSet<string> CommitValueOptions = new(StringComparer.Ordinal)
    {
        "message", "file", "reuse-message", "reedit-message", "fixup", "squash", "author",
        "date", "template", "cleanup", "trailer", PathspecFromFile,
    };

    private static readonly HashSet<string> AddValueOptions = new(StringComparer.Ordinal) { "chmod", PathspecFromFile };

    // Short options that take the rest of their cluster or the next word: git commit's; git add has none.
    private const string CommitShortValueOptions = "mFCct";

    /// <summary>The staging calls <paramref name="command"/> makes when <paramref name="dialect"/> runs it.</summary>
    public static List<GitStagingCall> FindStagingCalls(string command, ShellDialect dialect = ShellDialect.Unknown) =>
        ScanStaging(command, dialect, 0);

    /// <summary>The staging calls an argv array makes, read as <see cref="FindMergeRoutesInArgv"/> reads it.</summary>
    public static List<GitStagingCall> FindStagingCallsInArgv(IReadOnlyList<string> argv) =>
        CommandPosition.Envelope(argv) is { } envelope ? FindStagingCalls(envelope.Text, envelope.Dialect) : StagingOf(argv, 0);

    // Each reading gives the calls in line order. The first reading's list stands; a call another
    // reading sees more often than it is joined at the end, so no reading's call is lost.
    private static List<GitStagingCall> ScanStaging(string text, ShellDialect dialect, int depth)
    {
        var merged = new List<GitStagingCall>();
        foreach (var posix in Readings(dialect, text))
        {
            var reading = ShellReader.Read(text, posix);
            var calls = reading.Commands.SelectMany(command => StagingOf(command.Words, depth))
                .Concat(reading.Substitutions.SelectMany(substitution => ScanStaging(substitution, ShellDialect.Posix, depth + 1)))
                .ToList();
            if (merged.Count == 0)
            {
                merged = calls;
                continue;
            }
            foreach (var group in calls.GroupBy(call => call.Key))
                merged.AddRange(group.Skip(merged.Count(call => call.Key == group.Key)));
        }
        return merged;
    }

    private static List<GitStagingCall> StagingOf(IReadOnlyList<string> words, int depth)
    {
        var at = CommandPosition.Skip(words);
        if (at >= words.Count)
            return [];

        var program = CommandPosition.ProgramName(words[at]);
        var rest = words.Skip(at + 1).ToList();
        if (program == "git")
            return StagingCallOf(rest) is { } call ? [call] : [];
        return CommandPosition.ScriptOf(program, rest) is { Encoded: false } script && depth < MaxDepth
            ? ScanStaging(script.Text, script.Dialect, depth + 1)
            : [];
    }

    // git's own options, then add, stage or commit.
    private static GitStagingCall? StagingCallOf(List<string> rest)
    {
        string? directory = null;
        var at = 0;
        for (; at < rest.Count && IsFlag(rest[at]); at += GitValueOptions.Contains(rest[at]) ? 2 : 1)
        {
            if (rest[at] == "-C" && at + 1 < rest.Count)
                directory = Under(directory, rest[at + 1]);
        }
        if (at >= rest.Count)
            return null;

        var words = rest[(at + 1)..];
        return rest[at] switch
        {
            "commit" => CommitOf(directory, words),
            "add" or "stage" => AddOf(directory, words),
            _ => null,
        };
    }

    private static GitStagingCall CommitOf(string? directory, List<string> words)
    {
        var parsed = SplitOptions(words, CommitValueOptions, CommitShortValueOptions);
        return new GitStagingCall(GitStagingKind.Commit, directory, parsed.Paths,
            All: parsed.Has("all", "a"), Include: parsed.Has("include", "i"),
            PathspecFile: parsed.Value(PathspecFromFile), PathspecFileNul: parsed.Has("pathspec-file-nul"),
            Interactive: parsed.Has("patch", "p", "interactive"));
    }

    private static GitStagingCall? AddOf(string? directory, List<string> words)
    {
        var parsed = SplitOptions(words, AddValueOptions, "");
        if (parsed.Has("dry-run", "n"))
            return null;
        var update = parsed.Has("update", "u");
        var call = new GitStagingCall(GitStagingKind.Add, directory, parsed.Paths, Untracked: !update,
            PathspecFile: parsed.Value(PathspecFromFile), PathspecFileNul: parsed.Has("pathspec-file-nul"),
            Force: parsed.Has("force", "f"), Interactive: parsed.Has("patch", "p", "interactive", "i", "edit", "e"));
        if (call.NamesPaths)
            return call;
        return update || parsed.Has("all", "A") ? call with { Pathspecs = [":/"] } : null;
    }

    private sealed record ParsedOptions(HashSet<string> Flags, Dictionary<string, string> Values, List<string> Paths)
    {
        public bool Has(params string[] names) => names.Any(Flags.Contains);

        public string? Value(string name) => Values.GetValueOrDefault(name);
    }

    // The option names a call's words set (a long one without its dashes, a short cluster's letters up
    // to a value option), the long options' values, and its pathspecs: every other word, options and
    // paths in any order as git reads them, and every word past "--".
    private static ParsedOptions SplitOptions(List<string> words, HashSet<string> valueOptions, string shortValueOptions)
    {
        var parsed = new ParsedOptions(new(StringComparer.Ordinal), new(StringComparer.Ordinal), []);
        for (var i = 0; i < words.Count; i++)
        {
            var word = words[i];
            if (word == "--")
            {
                parsed.Paths.AddRange(words.Skip(i + 1));
                break;
            }
            if (!IsFlag(word))
                parsed.Paths.Add(word);
            else if (word.StartsWith("--", StringComparison.Ordinal))
                i += LongOption(word, i + 1 < words.Count ? words[i + 1] : null, valueOptions, parsed);
            else if (ShortCluster(word, parsed.Flags, shortValueOptions))
                i++;
        }
        return parsed;
    }

    // Records a long option and its value; returns 1 when the value is the next word.
    private static int LongOption(string word, string? next, HashSet<string> valueOptions, ParsedOptions parsed)
    {
        var parts = word[2..].Split('=', 2);
        parsed.Flags.Add(parts[0]);
        if (!valueOptions.Contains(parts[0]))
            return 0;
        var value = parts.Length == 2 ? parts[1] : next;
        if (value != null)
            parsed.Values[parts[0]] = value;
        return parts.Length == 2 ? 0 : 1;
    }

    // Adds a short cluster's letters up to its value option; true when that value is the next word.
    private static bool ShortCluster(string word, HashSet<string> flags, string shortValueOptions)
    {
        for (var c = 1; c < word.Length; c++)
        {
            flags.Add(word[c].ToString());
            if (shortValueOptions.Contains(word[c]))
                return c == word.Length - 1;
        }
        return false;
    }
}
