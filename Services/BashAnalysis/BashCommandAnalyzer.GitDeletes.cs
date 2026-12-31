namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>Deletes of a worktree, a branch or a remote ref.</summary>
public partial class BashCommandAnalyzer
{
    private const string WorktreeRemovalReason =
        "Raw worktree removal can lose uncommitted work or follow a link out of the tree. "
        + "From outside the tree run dydo archive worktree <path> (--dry-run first); use dydo archive list and restore to recover work";

    private const string GitOptionValue = @"(?:""[^""\r\n]*""|'[^'\r\n]*'|[^\s;&|'""]+)";

    [GeneratedRegex(LinearCommandStart + @"git(?:\s+-[cC]\s+" + GitOptionValue + @")*\s+worktree\s+remove\b[^;&|\r\n]*\s(?:-f+|--force)" + LinearCommandEnd, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    internal static partial Regex ForcedWorktreeRemoveRegex();

    private const string BareWorktreeArgument =
        @"\s(?:[^\s'""`;&|]*[/\\])?(?:worktrees(?:[/\\]+[^\s/\\'""`;&|]+)?|\.t3[/\\]+worktrees(?:[/\\]+[^\s/\\'""`;&|]+){2})[/\\]*(?:[\s'""`);&|]|$)";

    private const string DoubleQuotedWorktreeArgument =
        @"""(?:[^""\r\n]*[/\\])?(?:worktrees(?:[/\\]+[^/\\""\r\n]+)?|\.t3[/\\]+worktrees(?:[/\\]+[^/\\""\r\n]+){2})[/\\]*""";

    private const string SingleQuotedWorktreeArgument =
        @"'(?:[^'\r\n]*[/\\])?(?:worktrees(?:[/\\]+[^/\\'\r\n]+)?|\.t3[/\\]+worktrees(?:[/\\]+[^/\\'\r\n]+){2})[/\\]*'";

    private const string RecursiveDeleteWord = CommandPath + @"(?:rm|rmdir|rd|del|erase|ri|Remove-Item)\s";

    [GeneratedRegex(@"(?:^|[\s;&|(){}`!\\])" + RecursiveDeleteWord, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex RecursiveDeleteWordRegex();

    [GeneratedRegex(@"(?:\s-[a-zA-Z]*c\s*['""]|\bssh\s[^;&|'""]*['""])" + RecursiveDeleteWord, LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex QuotedRecursiveDeleteWordRegex();

    [GeneratedRegex(@"\A[^;&|\r\n]*\s(?:-[dfiIvrR]*[rR][dfiIvrR]*|--recursive|-rec(?:u(?:r(?:s(?:e)?)?)?)?|/s)(?:[\s:]|$)", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex RecursiveFlagRegex();

    [GeneratedRegex(@"\A[^;&|\r\n]*(?:" + BareWorktreeArgument + "|" + DoubleQuotedWorktreeArgument + "|" + SingleQuotedWorktreeArgument + ")", LinearIgnoreCase, DangerousPatternTimeoutMs)]
    private static partial Regex WorktreeArgumentRegex();

    internal static bool IsRecursiveWorktreeDelete(string command) =>
        DeletesAWorktree(command, RecursiveDeleteWordRegex()) || DeletesAWorktree(command, QuotedRecursiveDeleteWordRegex());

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
