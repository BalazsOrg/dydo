namespace DynaDocs.Services;

/// <summary>
/// One <c>git commit</c> a command line makes (DYD-1852): <see cref="Directory"/> is the tree git -C
/// names, relative to the call's directory, or null; <see cref="TakesWorkingTree"/> is true when the
/// commit takes more than the index, with -a, --all or pathspecs.
/// </summary>
internal sealed record GitCommitCall(string? Directory, bool TakesWorkingTree);

/// <summary>
/// The <c>git commit</c> calls a command line makes, read with the merge routes' rules: the same shell
/// readings, command position, substitutions and wrappers; another program's arguments are data.
/// </summary>
internal static partial class PrCallScanner
{
    // git commit's options that take the next word as their value, and the short ones that take the
    // rest of their cluster or the next word.
    private static readonly HashSet<string> CommitValueOptions = new(StringComparer.Ordinal)
    {
        "--message", "--file", "--reuse-message", "--reedit-message", "--fixup", "--squash", "--author",
        "--date", "--template", "--cleanup", "--trailer", "--pathspec-from-file",
    };

    private const string CommitShortValueOptions = "mFCct";

    /// <summary>The commits <paramref name="command"/> makes when <paramref name="dialect"/> runs it.</summary>
    public static List<GitCommitCall> FindCommits(string command, ShellDialect dialect = ShellDialect.Unknown) =>
        ScanCommits(command, dialect, 0);

    /// <summary>The commits an argv array makes, read as <see cref="FindMergeRoutesInArgv"/> reads it.</summary>
    public static List<GitCommitCall> FindCommitsInArgv(IReadOnlyList<string> argv) =>
        CommandPosition.Envelope(argv) is { } envelope ? FindCommits(envelope.Text, envelope.Dialect) : CommitsOf(argv, 0);

    private static List<GitCommitCall> ScanCommits(string text, ShellDialect dialect, int depth) =>
        [.. Readings(dialect, text)
            .Select(posix => ShellReader.Read(text, posix))
            .SelectMany(reading => reading.Commands.SelectMany(command => CommitsOf(command.Words, depth))
                .Concat(reading.Substitutions.SelectMany(substitution => ScanCommits(substitution, ShellDialect.Posix, depth + 1))))
            .Distinct()];

    private static List<GitCommitCall> CommitsOf(IReadOnlyList<string> words, int depth)
    {
        var at = CommandPosition.Skip(words);
        if (at >= words.Count)
            return [];

        var program = CommandPosition.ProgramName(words[at]);
        var rest = words.Skip(at + 1).ToList();
        if (program == "git")
            return CommitOf(rest) is { } commit ? [commit] : [];
        return CommandPosition.ScriptOf(program, rest) is { Encoded: false } script && depth < MaxDepth
            ? ScanCommits(script.Text, script.Dialect, depth + 1)
            : [];
    }

    // git's own options, then commit: -a, --all or any pathspec takes the working tree.
    private static GitCommitCall? CommitOf(List<string> rest)
    {
        string? directory = null;
        var at = 0;
        for (; at < rest.Count && IsFlag(rest[at]); at += GitValueOptions.Contains(rest[at]) ? 2 : 1)
        {
            if (rest[at] == "-C" && at + 1 < rest.Count)
                directory = Under(directory, rest[at + 1]);
        }
        return at < rest.Count && rest[at] == "commit" ? new GitCommitCall(directory, TakesWorkingTree(rest[(at + 1)..])) : null;
    }

    // -a, --all, or a pathspec: a word past the options, or past "--".
    private static bool TakesWorkingTree(List<string> words)
    {
        var workingTree = false;
        for (var i = 0; i < words.Count; i++)
        {
            var word = words[i];
            if (word == "--")
                return workingTree || i + 1 < words.Count;
            if (!IsFlag(word))
                return true;
            var (all, takesNext) = word.StartsWith("--", StringComparison.Ordinal)
                ? (word == "--all", CommitValueOptions.Contains(word))
                : ShortCluster(word);
            workingTree |= all;
            if (takesNext)
                i++;
        }
        return workingTree;
    }

    // A short cluster such as -am: whether it holds -a before a value option, and whether that value
    // option ends the cluster, so its value is the next word.
    private static (bool All, bool TakesNext) ShortCluster(string word)
    {
        var all = false;
        for (var c = 1; c < word.Length; c++)
        {
            all |= word[c] == 'a';
            if (CommitShortValueOptions.Contains(word[c]))
                return (all, c == word.Length - 1);
        }
        return (all, false);
    }
}
