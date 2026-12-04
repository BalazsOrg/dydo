namespace DynaDocs.Services;

/// <summary>What a staging git call is: a <c>git add</c> (or <c>git stage</c>) or a <c>git commit</c>.</summary>
internal enum GitStagingKind { Add, Commit }

/// <summary>
/// One <c>git add</c> or <c>git commit</c> a command line makes (DYD-1852). <see cref="Directory"/> is
/// the tree git -C names, relative to the call's directory, or null. <see cref="Pathspecs"/> are the
/// paths it names, as written. A commit's <see cref="All"/> is -a or --all, its <see cref="Include"/>
/// -i or --include; an add's <see cref="Untracked"/> is false for -u, which stages tracked files only.
/// An add of -A or -u with no paths names the whole tree, <c>:/</c>.
/// </summary>
internal sealed record GitStagingCall(GitStagingKind Kind, string? Directory, IReadOnlyList<string> Pathspecs,
    bool All = false, bool Include = false, bool Untracked = true)
{
    /// <summary>A value key: records compare lists by reference, so readings dedupe on this.</summary>
    public string Key => $"{Kind}\0{Directory}\0{All}\0{Include}\0{Untracked}\0{string.Join('\0', Pathspecs)}";
}

/// <summary>
/// The <c>git add</c> and <c>git commit</c> calls a command line makes, in line order, read with the
/// merge routes' rules: the same shell readings, command position, substitutions and wrappers; another
/// program's arguments are data.
/// </summary>
internal static partial class PrCallScanner
{
    // Options that take the next word as their value: git commit's, and git add's.
    private static readonly HashSet<string> CommitValueOptions = new(StringComparer.Ordinal)
    {
        "--message", "--file", "--reuse-message", "--reedit-message", "--fixup", "--squash", "--author",
        "--date", "--template", "--cleanup", "--trailer", "--pathspec-from-file",
    };

    private static readonly HashSet<string> AddValueOptions = new(StringComparer.Ordinal) { "--chmod", "--pathspec-from-file" };

    // Short options that take the rest of their cluster or the next word: git commit's; git add has none.
    private const string CommitShortValueOptions = "mFCct";

    /// <summary>The staging calls <paramref name="command"/> makes when <paramref name="dialect"/> runs it.</summary>
    public static List<GitStagingCall> FindStagingCalls(string command, ShellDialect dialect = ShellDialect.Unknown) =>
        ScanStaging(command, dialect, 0);

    /// <summary>The staging calls an argv array makes, read as <see cref="FindMergeRoutesInArgv"/> reads it.</summary>
    public static List<GitStagingCall> FindStagingCallsInArgv(IReadOnlyList<string> argv) =>
        CommandPosition.Envelope(argv) is { } envelope ? FindStagingCalls(envelope.Text, envelope.Dialect) : StagingOf(argv, 0);

    private static List<GitStagingCall> ScanStaging(string text, ShellDialect dialect, int depth) =>
        [.. Readings(dialect, text)
            .Select(posix => ShellReader.Read(text, posix))
            .SelectMany(reading => reading.Commands.SelectMany(command => StagingOf(command.Words, depth))
                .Concat(reading.Substitutions.SelectMany(substitution => ScanStaging(substitution, ShellDialect.Posix, depth + 1))))
            .DistinctBy(call => call.Key)];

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
        var (flags, paths) = SplitOptions(words, CommitValueOptions, CommitShortValueOptions);
        return new GitStagingCall(GitStagingKind.Commit, directory, paths,
            All: flags.Contains("all") || flags.Contains("a"), Include: flags.Contains("include") || flags.Contains("i"));
    }

    private static GitStagingCall? AddOf(string? directory, List<string> words)
    {
        var (flags, paths) = SplitOptions(words, AddValueOptions, "");
        if (flags.Contains("n") || flags.Contains("dry-run"))
            return null;
        var update = flags.Contains("u") || flags.Contains("update");
        var whole = update || flags.Contains("A") || flags.Contains("all");
        if (paths.Count == 0)
            return whole ? new GitStagingCall(GitStagingKind.Add, directory, [":/"], Untracked: !update) : null;
        return new GitStagingCall(GitStagingKind.Add, directory, paths, Untracked: !update);
    }

    // The option names a call's words set (a long one without its dashes, a short cluster's letters up
    // to a value option) and its pathspecs: every other word, options and paths in any order as git
    // reads them, and every word past "--".
    private static (HashSet<string> Flags, List<string> Paths) SplitOptions(List<string> words, HashSet<string> valueOptions, string shortValueOptions)
    {
        var flags = new HashSet<string>(StringComparer.Ordinal);
        var paths = new List<string>();
        for (var i = 0; i < words.Count; i++)
        {
            var word = words[i];
            if (word == "--")
            {
                paths.AddRange(words.Skip(i + 1));
                break;
            }
            if (!IsFlag(word))
                paths.Add(word);
            else if (word.StartsWith("--", StringComparison.Ordinal))
            {
                flags.Add(word[2..].Split('=', 2)[0]);
                if (valueOptions.Contains(word))
                    i++;
            }
            else if (ShortCluster(word, flags, shortValueOptions))
                i++;
        }
        return (flags, paths);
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
