namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Services;
using DynaDocs.Utils;

/// <summary>
/// The guard's side of <c>dydo guard lift</c> (DR 075 §9). The lift is the user's: the guard refuses
/// it in any agent tool call, and agents may not reach its record. The record's folder is off-limits
/// in <see cref="OffLimitsService"/>; here a shell command word that names that folder, or a command
/// changing the folder that holds it, is refused too, since a command may write a path its words name
/// without the shell analyzer seeing a file operation (git's own options among them).
/// </summary>
public static partial class GuardCommand
{
    // dydo guard's own options that take a value; the subcommand is the first word that is neither.
    private static readonly HashSet<string> GuardValueOptions =
        new(StringComparer.OrdinalIgnoreCase) { "--action", "--path", "--command", "--host" };

    // git's global options that take a value, before its subcommand; -C also moves where git runs.
    private static readonly HashSet<string> GitGlobalValueOptions =
        new(StringComparer.Ordinal) { "-C", "-c", "--git-dir", "--work-tree", "--namespace", "--config-env" };

    // git options whose value is text, never a file: a message, a search, an identity or a format.
    private static readonly HashSet<string> GitTextOptions =
        new(StringComparer.Ordinal) { "-m", "--message", "--grep", "--author", "--committer", "-S", "-G", "-e", "--format", "--pretty" };

    /// <summary>
    /// Refuses a command that runs <c>dydo guard lift</c>, anywhere in a chain, pipe or subshell and
    /// through every invocation form <paramref name="scan"/> reads; the lift is never an agent's to run.
    /// </summary>
    private static int? BlockIfGuardLift(string command, DydoInvocationScanner.Scan scan)
    {
        if (!RunsDydo(command, scan, IsGuardLiftInvocation, LooseGuardLiftRegex()))
            return null;

        Console.Error.WriteLine("BLOCKED: dydo guard lift is user-only. Agents cannot run it.");
        Console.Error.WriteLine("  Only the user can lift the guard, from their own terminal.");
        Console.Error.WriteLine("  Ask the user to run it if a protected file must change.");
        return ExitCodes.ToolError;
    }

    // guard, then its options, then lift as the subcommand: an option's value (--path lift) is not one.
    private static bool IsGuardLiftInvocation(IReadOnlyList<string> words)
    {
        if (words.Count < 2 || !string.Equals(words[0], "guard", StringComparison.OrdinalIgnoreCase))
            return false;

        var at = 1;
        while (at < words.Count && words[at].StartsWith('-'))
            at += GuardValueOptions.Contains(words[at]) ? 2 : 1;
        return at < words.Count && string.Equals(words[at], "lift", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Refuses a command whose words name the lift record's folder, read from the directory each
    /// command runs in (<paramref name="directory"/>, moved by git's -C). Only a word that may name a
    /// file counts: git's message, search, identity and format values do not. Where the scan cannot
    /// be sure, any mention in the command's text counts, failing closed.
    /// </summary>
    private static int? BlockIfNamesLiftRecord(string command, DydoInvocationScanner.Scan scan, string directory, GuardLift lift)
    {
        var named = scan.Commands.Any(words => PathOperands(words, directory).Any(operand => lift.IsNamedBy(operand.Word, operand.Directory)))
            || (scan.Uncertain && lift.IsNamedIn(command));
        if (!named)
            return null;

        Console.Error.WriteLine("BLOCKED: Command names the guard lift record, which is off-limits to all agents.");
        Console.Error.WriteLine($"  Path: {lift.RecordFolder}");
        Console.Error.WriteLine("  Only the user opens the guard, with dydo guard lift in their own terminal.");
        return ExitCodes.ToolError;
    }

    /// <summary>
    /// The words of one command that may name a file, each with the directory a relative one is read
    /// from: every word, the value after a word's '=' (--file=x, include.path=x) and a short option's
    /// value glued on (-fx), but for git's text operands. git's global -C moves the directory for the
    /// words after it.
    /// </summary>
    private static IEnumerable<(string Word, string Directory)> PathOperands(IReadOnlyList<string> words, string directory)
    {
        var at = CommandPosition.Skip(words);
        var git = at < words.Count && CommandPosition.ProgramName(words[at]) == "git";
        var subcommand = git ? GitSubcommandAt(words, at) : words.Count;
        var text = git ? GitTextOperands(words, subcommand) : [];
        for (var i = 0; i < words.Count; i++)
        {
            if (text.Contains(i))
                continue;

            var word = words[i];
            yield return (word, directory);
            if (word.IndexOf('=') is var equals and >= 0)
                yield return (word[(equals + 1)..], directory);
            if (word.Length > 2 && word[0] == '-' && word[1] != '-')
                yield return (word[2..], directory);
            if (git && i > at && i < subcommand && GitGlobalValueOptions.Contains(word) && i + 1 < words.Count)
            {
                yield return (words[++i], directory);
                if (word == "-C")
                    directory = PathUtils.CollapseRelativeSegments(Path.Combine(directory, words[i]));
            }
        }
    }

    // git's subcommand: the first word after git that is neither a global option nor its value.
    private static int GitSubcommandAt(IReadOnlyList<string> words, int git)
    {
        var at = git + 1;
        while (at < words.Count && words[at].StartsWith('-'))
            at += GitGlobalValueOptions.Contains(words[at]) ? 2 : 1;
        return at;
    }

    // The words after git's subcommand that are text, never a file: a text option and its value
    // (-m msg, --grep=text, -Stext), and git grep's pattern.
    private static HashSet<int> GitTextOperands(IReadOnlyList<string> words, int subcommand)
    {
        var text = new HashSet<int>();
        for (var i = subcommand + 1; i < words.Count; i++)
        {
            if (!IsGitTextValue(words[i]))
                continue;
            text.Add(i);
            if (GitTextOptions.Contains(words[i]))
                text.Add(++i);
        }

        if (subcommand < words.Count && words[subcommand] == "grep" && GrepPatternAt(words, subcommand + 1) is var pattern and >= 0)
            text.Add(pattern);
        return text;
    }

    // git grep's pattern is its first operand, unless an -e or -f, alone or in a cluster (-ie),
    // gave the patterns first; then every operand is a revision or a path. -1 when there is none.
    private static int GrepPatternAt(IReadOnlyList<string> words, int from)
    {
        for (var at = from; at < words.Count && words[at] != "--"; at++)
        {
            var word = words[at];
            if (!word.StartsWith('-'))
                return at;
            if (!word.StartsWith("--", StringComparison.Ordinal) && word.IndexOfAny(['e', 'f']) > 0)
                return -1;
        }

        return -1;
    }

    // -m msg, --grep=text, or a short one with its value glued on (-mmsg, -Stext).
    private static bool IsGitTextValue(string word) =>
        GitTextOptions.Any(option => word.StartsWith(option.Length == 2 ? option : option + "=", StringComparison.Ordinal))
        || GitTextOptions.Contains(word);

    /// <summary>
    /// A shell operation that changes the folder holding the lift record's folder, the git common dir:
    /// moving it, copying into it, deleting it or changing its permissions reaches the record too.
    /// </summary>
    private static int? BlockIfLiftRecordContainer(FileOperation op, GuardLift lift)
    {
        if (!lift.IsRecordContainer(op.Path))
            return null;

        Console.Error.WriteLine("BLOCKED: Command changes the folder that holds the guard lift record.");
        Console.Error.WriteLine($"  Path: {op.Path}");
        Console.Error.WriteLine($"  Detected: {op.Type} via {op.Command}");
        return ExitCodes.ToolError;
    }

    [GeneratedRegex(@"\bdydo\b[\s\S]*?\bguard\b[\s\S]*?\blift\b", RegexOptions.IgnoreCase)]
    private static partial Regex LooseGuardLiftRegex();
}
