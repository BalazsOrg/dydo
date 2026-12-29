namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>Deletes of a worktree, a branch or a remote ref.</summary>
public partial class BashCommandAnalyzer
{
    private const string WorktreeRemovalReason =
        "Raw worktree removal can lose uncommitted work or follow a link out of the tree. "
        + "From outside the tree run dydo archive worktree <path> (--dry-run first); use dydo archive list and restore to recover work";

    // One git -C/-c value: double- or single-quoted (spaces allowed), or a bare word.
    private const string GitOptionValue = @"(?:""[^""\r\n]*""|'[^'\r\n]*'|[^\s;&|'""]+)";

    // git worktree remove with a force flag (-f, git's repeated -ff, --force), after any git -C/-c
    // options, quoted or not. Plain removal is also refused by RunsDestructiveGit.
    [GeneratedRegex(LinearCommandStart + @"git(?:\s+-[cC]\s+" + GitOptionValue + @")*\s+worktree\s+remove\b[^;&|\r\n]*\s(?:-f+|--force)" + LinearCommandEnd, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex ForcedWorktreeRemoveRegex();

    // A worktree path argument: an optional prefix ending in a separator, then a worktrees folder, one
    // entry in it, or T3's .t3/worktrees/<project>/<thread>, then optional trailing separators and the
    // character that ends the argument.
    private const string BareWorktreeArgument =
        @"\s(?:[^\s'""`;&|]*[/\\])?(?:worktrees(?:[/\\]+[^\s/\\'""`;&|]+)?|\.t3[/\\]+worktrees(?:[/\\]+[^\s/\\'""`;&|]+){2})[/\\]*(?:[\s'""`);&|]|$)";

    private const string DoubleQuotedWorktreeArgument =
        @"""(?:[^""\r\n]*[/\\])?(?:worktrees(?:[/\\]+[^/\\""\r\n]+)?|\.t3[/\\]+worktrees(?:[/\\]+[^/\\""\r\n]+){2})[/\\]*""";

    private const string SingleQuotedWorktreeArgument =
        @"'(?:[^'\r\n]*[/\\])?(?:worktrees(?:[/\\]+[^/\\'\r\n]+)?|\.t3[/\\]+worktrees(?:[/\\]+[^/\\'\r\n]+){2})[/\\]*'";

    // A recursive delete of a worktree itself: the argument is a worktrees folder or one entry in it
    // (T3's .t3/worktrees/<project>/<thread> counts two deep), so a delete inside a tree, such as its
    // bin or obj, stays allowed. Recursive means rm -r/-R/--recursive (flag clusters of rm's own
    // letters, so -f alone and PowerShell's -Force do not count), PowerShell -Recurse and its prefixes,
    // and cmd's rd /s. The argument is bare (a name ends at whitespace) or quoted (a name may hold
    // spaces and ends at the closing quote). An accident guard, not a shell parser: a worktree outside
    // a worktrees folder is not recognised.
    // NonBacktracking has no lookaheads, so the delete word is found first, then the flag and the
    // argument are two matches from the whitespace after it, each before the next separator (DYD-610).
    private const string RecursiveDeleteWord = CommandPath + @"(?:rm|rmdir|rd|del|erase|ri|Remove-Item)\s";

    [GeneratedRegex(@"(?:^|[\s;&|(){}`!\\])" + RecursiveDeleteWord, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex RecursiveDeleteWordRegex();

    // The quote-opening contexts are searched apart: ssh's can span delete words the search above must
    // still find one by one.
    [GeneratedRegex(@"(?:\s-[a-zA-Z]*c\s*['""]|\bssh\s[^;&|'""]*['""])" + RecursiveDeleteWord, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex QuotedRecursiveDeleteWordRegex();

    [GeneratedRegex(@"\A[^;&|\r\n]*\s(?:-[dfiIvrR]*[rR][dfiIvrR]*|--recursive|-rec(?:u(?:r(?:s(?:e)?)?)?)?|/s)(?:[\s:]|$)", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex RecursiveFlagRegex();

    [GeneratedRegex(@"\A[^;&|\r\n]*(?:" + BareWorktreeArgument + "|" + DoubleQuotedWorktreeArgument + "|" + SingleQuotedWorktreeArgument + ")", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex WorktreeArgumentRegex();

    internal static bool IsRecursiveWorktreeDelete(string command) =>
        DeletesAWorktree(command, RecursiveDeleteWordRegex()) || DeletesAWorktree(command, QuotedRecursiveDeleteWordRegex());

    // Each delete word in turn. A later word before the separator that ends the earlier one's text sees
    // only part of that text, so it cannot match where the earlier one did not, and is skipped.
    private static bool DeletesAWorktree(string command, Regex deleteWord)
    {
        var seenUntil = -1;
        for (var word = deleteWord.Match(command); word.Success; word = deleteWord.Match(command, word.Index + word.Length - 1))
        {
            var after = word.Index + word.Length - 1;
            if (after <= seenUntil)
                continue;
            var rest = command.AsSpan(after);
            if (RecursiveFlagRegex().IsMatch(rest) && WorktreeArgumentRegex().IsMatch(rest))
                return true;
            var separator = rest.IndexOfAny(";&|\r\n");
            seenUntil = separator < 0 ? command.Length : after + separator;
        }
        return false;
    }

    private static bool RunsDestructiveGit(string command) => command.Contains("git", StringComparison.OrdinalIgnoreCase) && Runs(command, DestructiveGitCall).Found;

    private static bool DestructiveGitCall(IReadOnlyList<string> words)
    {
        if (ProgramCall(words) is not { Program: "git" } call) return false;
        var args = call.Arguments;
        var at = 0;
        while (at < args.Count && args[at].StartsWith('-'))
        {
            if (args[at] is "-C" or "-c" or "--git-dir" or "--work-tree" or "--namespace" or "--config-env") at += 2;
            else at++;
        }
        if (at >= args.Count) return false;
        var verb = args[at];
        var tail = args.Skip(at + 1).ToArray();
        return verb switch
        {
            "branch" => tail.Any(a => a == "-D" || ShortFlag(a, 'D'))
                || tail.Any(a => a == "--delete" || ShortFlag(a, 'd')) && tail.Any(a => a == "--force" || ShortFlag(a, 'f')),
            "update-ref" => tail.Contains("-d") && tail.Any(a => a.StartsWith("refs/heads/", StringComparison.Ordinal)),
            "push" => tail.Any(a => a is "--delete" or "-d" or "--prune" or "--mirror" || a.StartsWith(':') || a.StartsWith("+:", StringComparison.Ordinal)),
            "worktree" => tail.FirstOrDefault() == "remove",
            _ => false
        };
    }

    private static bool ShortFlag(string argument, char flag) => argument.StartsWith('-') && !argument.StartsWith("--", StringComparison.Ordinal) && argument.AsSpan(1).Contains(flag);
}
