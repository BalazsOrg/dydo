namespace DynaDocs.Commands;

using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

public static partial class GuardCommand
{
    /// <summary>
    /// The command nudges that are not warns: a notice prints and passes, a block refuses.
    /// </summary>
    internal static int? CheckBlockNudges(string command, GuardEnv env, ShellDialect shell = ShellDialect.Unknown,
        Func<int, string?>? prBodyAt = null, NudgeMatching? matching = null)
    {
        try
        {
            foreach (var (nudge, match) in MatchingCommandNudges(command, env, prBodyAt,
                matching ?? new NudgeMatching(command, shell)))
            {
                if (IsWarn(nudge)) continue;
                var verdict = EnforceNudge(nudge, match);
                if (verdict == null) continue;
                // A message that repeats the agent's words holds only the matched part (DYD-4422).
                if (match.Index > 0 && nudge.Message.Contains('$'))
                    Console.Error.WriteLine("  Change only that part of your command. What stands before it, such as a cd, still belongs to it.");
                return verdict;
            }
            return null;
        }
        catch (RegexMatchTimeoutException)
        {
            return RefuseComplexNudge();
        }
    }

    /// <summary>
    /// The command warn nudges, and the mode-set reminder when <paramref name="modeSet"/>, as one
    /// once-only step (<see cref="EnforceWarns"/>). <paramref name="prBodyAt"/> gives the text of the
    /// body file a <c>gh pr create</c> launched at an index reads (<see cref="PrBodyAt"/>).
    /// </summary>
    internal static int? CheckWarnNudges(string command, GuardEnv env, bool modeSet = false, ShellDialect shell = ShellDialect.Unknown,
        Func<int, string?>? prBodyAt = null, NudgeMatching? matching = null)
    {
        try
        {
            var warns = MatchingCommandNudges(command, env, prBodyAt, matching ?? new NudgeMatching(command, shell))
                .Where(m => IsWarn(m.Nudge))
                .Select(m => new WarnStep(m.Nudge, m.Match, CommandWarnMarkerName(m.Nudge.Pattern, command),
                    "Run the same command again to proceed anyway."))
                .ToList();
            if (modeSet)
                warns.Add(new WarnStep(ModeSetNudge, Match.Empty, CommandWarnMarkerName(ModeSetNudge.Pattern, command),
                    "Run the same command again to proceed anyway."));
            return EnforceWarns(warns, env);
        }
        catch (RegexMatchTimeoutException)
        {
            return RefuseComplexNudge();
        }
    }

    private static int RefuseComplexNudge()
    {
        Console.Error.WriteLine("BLOCKED: The guard check timed out. Run the same command again.");
        return ExitCodes.ToolError;
    }

    // The review-block nudge, shipped or a dydo.json copy (a pre-DYD-736 one refreshed by
    // MergeSystemNudges), also reads the body file of a gh pr create that is the line's only command (DYD-639).
    private static IEnumerable<(NudgeConfig Nudge, Match Match)> MatchingCommandNudges(string command, GuardEnv env,
        Func<int, string?>? prBodyAt, NudgeMatching matching)
    {
        foreach (var nudge in MergeSystemNudges(env.Config?.Nudges))
        {
            if (!nudge.IsCommandMatch)
                continue;

            Match? match = null;
            if (IsWarn(nudge) && ConfigFactory.SameNudge(nudge, ConfigFactory.InstallNudge))
                match = matching.InstallWarning();
            else if (MayMatchNudge(nudge.Pattern, command) && CompiledNudge(nudge.Pattern) is { } pattern)
                match = nudge.Pattern == ConfigFactory.ReviewBlockPattern && prBodyAt != null
                    ? FirstUnclearedMatch(pattern, command, matching, prBodyAt)
                    : FirstRunningMatch(pattern, command, matching);
            if (match != null)
                yield return (nudge, match);
        }
    }

    private static Match? FirstRunningMatch(Regex pattern, string command, NudgeMatching matching) =>
        RunningMatches(pattern, command, matching).FirstOrDefault().Match;

    // The warning also reads the command's words, which quotes can keep out of the raw text, so only
    // its pattern is skipped for a command that lacks what the pattern needs.
    private static Match? FirstInstallMatch(string command, ShellDialect shell, NudgeMatching matching)
    {
        var installs = InstallCommandAnalysis.Read(command, shell);
        var other = MayMatchNudge(ConfigFactory.InstallNudge.Pattern, command) && CompiledNudge(ConfigFactory.InstallNudge.Pattern) is { } pattern
            ? RunningMatches(pattern, command, matching).FirstOrDefault(hit => !installs.Resolved(hit.Match.Groups[1].Index)).Match
            : null;
        if (installs.FirstWarning(matching.Counts) is not { } warning
            || other != null && other.Groups[1].Index < warning.Start.Value)
            return other;

        return matching.Match(InstallCapture(), command[warning]);
    }

    [GeneratedRegex(@"([\s\S]+)")]
    private static partial Regex InstallCapture();

    // The first running match that its call's own body file does not clear. A call's body file is
    // its body as an inline one is, after its launch words: the pattern re-read on those words and
    // that body alone decides, so no other call's text clears it (DYD-639). A call behind an
    // assignment or env is no lone call, so its file is never read: the prefix can redirect what gh
    // opens (DYD-731 Option A, DYD-736).
    private static Match? FirstUnclearedMatch(Regex pattern, string command, NudgeMatching matching, Func<int, string?> bodyAt) =>
        RunningMatches(pattern, command, matching)
            .FirstOrDefault(running => bodyAt(running.Launch) is not { } body
                || matching.Match(pattern, running.Match.Value + "\n" + body) is { Success: true, Index: 0 })
            .Match;

    /// <summary>
    /// Each match of <paramref name="pattern"/> whose launch word, the text past any space or
    /// separator the match opens with, sits where a command runs (<see cref="BashCommandAnalyzer.NudgeClassifier"/>),
    /// excluding only recognized quoted data operands, comments and data bodies, with that launch
    /// word's index. Unquoted and ambiguous quoted operands count. Each later try starts past the
    /// last launch word.
    /// </summary>
    private static IEnumerable<(Match Match, int Launch)> RunningMatches(Regex pattern, string command, NudgeMatching matching)
    {
        var match = matching.Match(pattern, command);
        while (match.Success)
        {
            var launch = match.Index;
            while (launch < match.Index + match.Length && (char.IsWhiteSpace(command[launch]) || command[launch] is ';' or '&' or '|'))
                launch++;
            if (matching.Counts(launch))
                yield return (match, launch);
            match = launch < command.Length ? matching.Match(pattern, command, launch + 1) : Match.Empty;
        }
    }

    private static bool IsWarn(NudgeConfig nudge) =>
        string.Equals(nudge.Severity, "warn", StringComparison.OrdinalIgnoreCase);

    private static readonly TimeSpan NudgeMatchTimeout = TimeSpan.FromMilliseconds(250);

    // A pattern's text alone decides how it compiles, so no change to dydo.json makes an entry stale (DYD-1215).
    private static readonly ConcurrentDictionary<string, Regex?> CompiledNudges = new(StringComparer.Ordinal);

    /// <summary>Told each nudge pattern as it is compiled, so a test can count them; unset outside tests.</summary>
    internal static Action<string>? NudgeCompiling { get; set; }

    // Only a shipped pattern says what it needs; any other, such as a project's own, always runs.
    private static bool MayMatchNudge(string pattern, string command) =>
        RequiredText.MayMatch(command, ConfigFactory.DefaultNudges.Find(nudge => nudge.Pattern == pattern)?.Required ?? []);

    private static Regex? CompiledNudge(string pattern) => CompiledNudges.GetOrAdd(pattern, CompileNudgePattern);

    private static Regex? CompileNudgePattern(string pattern)
    {
        NudgeCompiling?.Invoke(pattern);
        try
        {
            // NonBacktracking throws on a lookaround, and a native process's first throw costs about 35 ms
            // (DYD-2091), so a pattern with one goes straight to the bounded backtracking matcher.
            if (ConfigFactory.DefaultNudges.Any(nudge => nudge.Pattern == pattern) && !LookaroundRegex().IsMatch(pattern))
            {
                try { return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.NonBacktracking, NudgeMatchTimeout); }
                catch (NotSupportedException) { /* Anything else it cannot build, such as a backreference, gets the bounded matcher too. */ }
            }
            return new Regex(pattern, RegexOptions.IgnoreCase, NudgeMatchTimeout);
        }
        catch (ArgumentException) { return null; }
    }

    [GeneratedRegex(@"\(\?<?[=!]")]
    private static partial Regex LookaroundRegex();

    // One invocation shares its classification and its cumulative matching budget across patterns,
    // block checks, body-file checks and warn checks. A timeout cannot become a warn retry.
    internal sealed class NudgeMatching(string command, ShellDialect shell)
    {
        private Func<int, bool>? _counts;
        private Match? _install;
        private TimeSpan _elapsed;
        private readonly Dictionary<Regex, Regex> _bounded = [];

        public bool Counts(int index) => (_counts ??= BashCommandAnalyzer.NudgeClassifier(command, shell))(index);

        public Match? InstallWarning()
        {
            _install ??= FirstInstallMatch(command, shell, this) ?? System.Text.RegularExpressions.Match.Empty;
            return _install.Success ? _install : null;
        }

        public Match Match(Regex pattern, string text, int start = 0)
        {
            if (_elapsed >= NudgeMatchTimeout)
                throw new RegexMatchTimeoutException(text, pattern.ToString(), NudgeMatchTimeout);
            if (pattern.MatchTimeout != NudgeMatchTimeout)
            {
                if (!_bounded.TryGetValue(pattern, out var bounded))
                {
                    bounded = new Regex(pattern.ToString(), pattern.Options, NudgeMatchTimeout);
                    _bounded.Add(pattern, bounded);
                }
                pattern = bounded;
            }
            var since = System.Diagnostics.Stopwatch.GetTimestamp();
            Match result;
            try { result = pattern.Match(text, start); }
            finally { _elapsed += System.Diagnostics.Stopwatch.GetElapsedTime(since); }
            if (_elapsed >= NudgeMatchTimeout)
                throw new RegexMatchTimeoutException(text, pattern.ToString(), NudgeMatchTimeout);
            return result;
        }
    }

    /// <summary>
    /// Applies a matched notice or block nudge. Returns an exit code when the call is blocked, null
    /// to continue with the next nudge.
    /// </summary>
    private static int? EnforceNudge(NudgeConfig nudge, Match match)
    {
        var message = ExpandNudgeMessage(nudge, match);
        if (string.Equals(nudge.Severity, "notice", StringComparison.OrdinalIgnoreCase))
        {
            Console.Error.WriteLine($"NOTICE: {message}");
            return null;
        }

        Console.Error.WriteLine($"BLOCKED: {message}");
        return ExitCodes.ToolError;
    }

    private static string ExpandNudgeMessage(NudgeConfig nudge, Match match)
    {
        var message = nudge.Message;
        for (int i = 1; i < match.Groups.Count; i++)
            message = message.Replace($"${i}", match.Groups[i].Value.Trim());
        return message;
    }

    /// <summary>
    /// A matched warn nudge. <see cref="MarkerName"/> names its pass-through marker, so each nudge
    /// lane keys its own.
    /// </summary>
    private readonly record struct WarnStep(NudgeConfig Nudge, Match Match, string MarkerName, string RetryHint);

    /// <summary>
    /// Warns block once and pass the rerun, all of a call's warns together: while any has no marker,
    /// each unmarked one gets its marker and its message and the call is blocked; once all are
    /// marked, the call spends every marker and passes. The marker is global, not per-agent (DR-041);
    /// a command warn's also names the command (<see cref="CommandWarnMarkerName"/>).
    /// Callers run this only after every hard block on the call has passed (DYD-386).
    /// </summary>
    private static int? EnforceWarns(IReadOnlyList<WarnStep> warns, GuardEnv env)
    {
        if (warns.Count == 0)
            return null;

        Directory.CreateDirectory(env.MarkerDir);
        var unmarked = warns.Where(w => !File.Exists(Path.Combine(env.MarkerDir, w.MarkerName))).ToList();
        if (unmarked.Count == 0)
        {
            foreach (var warn in warns)
                File.Delete(Path.Combine(env.MarkerDir, warn.MarkerName));
            return null;
        }

        foreach (var warn in unmarked)
        {
            File.WriteAllText(Path.Combine(env.MarkerDir, warn.MarkerName), DateTime.UtcNow.ToString("o"));
            Console.Error.WriteLine($"BLOCKED: {ExpandNudgeMessage(warn.Nudge, warn.Match)}");
            Console.Error.WriteLine($"  ({warn.RetryHint})");
        }

        return ExitCodes.ToolError;
    }

    internal static string ComputeNudgeHash(string pattern)
    {
        var bytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(pattern));
        return Convert.ToHexString(bytes)[..8].ToLowerInvariant();
    }

    /// <summary>
    /// A command warn's pass-through marker, keyed by its nudge and by the command with whitespace
    /// runs collapsed, so only the same command retried passes (DYD-503). Still global: no agent or
    /// session in the key (DR-041).
    /// </summary>
    internal static string CommandWarnMarkerName(string pattern, string command)
    {
        var normalised = Regex.Replace(command, "[ \t\r\n]+", " ").Trim(' ');
        var bytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(normalised));
        return $".nudge-{ComputeNudgeHash(pattern)}-{Convert.ToHexString(bytes)[..16].ToLowerInvariant()}";
    }

    /// <summary>
    /// Shipped default texts that a dydo.json can still carry; nothing rewrites dydo.json nudges
    /// (init --join included), so the guard refreshes a match to the current default for its
    /// pattern, or drops it when none remains. A message the user edited matches nothing here and
    /// stays.
    /// </summary>
    private static readonly HashSet<string> StaleNudgeMessages =
    [
        "Open-ended Bash poll-loop detected. Prefer a bounded for i in {1..30}; do ...; sleep 1; done, or `gh run watch`, or `dydo wait` for dydo-native waits. Open-ended polls have caused agent crashes (issue 0177).",
        "Use dydo worktree commands instead of git worktree directly.",
        "Use dydo worktree cleanup instead of deleting worktree directories directly.",
        "dydo worktree merge --force bypasses the pre-merge safety check and WILL destroy uncommitted files. If the list shown was only generated artifacts (under 'N generated artifacts ignored'), --force is safe. If any source/test/task files were listed as suspicious, commit them first - re-run to proceed anyway.",
        "Tier-1 agents are managers (Decision 026): delegate implementation to a run-sprint workflow unless this change is trivial. Rule of thumb: if it needs a reviewer, it needs a workflow.",
    ];

    /// <summary>
    /// A nudge's identity is its match form and pattern: a new-file entry never satisfies,
    /// replaces, or is rebuilt by a command default, whatever its pattern. Only the block-severity
    /// system nudges (H19 indirect invocation, all command nudges) are forced: they cannot be
    /// removed or downgraded via dydo.json, and a weakened severity is forced back to block without
    /// clobbering a customized message. Non-block defaults, the new-file notice included, are never
    /// added back here.
    /// </summary>
    internal static List<NudgeConfig> MergeSystemNudges(List<NudgeConfig>? configNudges)
    {
        var nudges = configNudges?.ToList() ?? [];
        RefreshPreDyd736ReviewBlockCopies(nudges);

        for (int i = nudges.Count - 1; i >= 0; i--)
        {
            if (!nudges[i].IsCommandMatch || !StaleNudgeMessages.Contains(nudges[i].Message))
                continue;

            var current = ConfigFactory.DefaultNudges.FirstOrDefault(d => d.IsCommandMatch && d.Pattern == nudges[i].Pattern);
            if (current == null)
                nudges.RemoveAt(i);
            else
                nudges[i] = current;
        }

        foreach (var defaultNudge in ConfigFactory.DefaultNudges)
        {
            if (!defaultNudge.IsCommandMatch || !string.Equals(defaultNudge.Severity, "block", StringComparison.OrdinalIgnoreCase))
                continue;

            var existingIndex = nudges.FindIndex(n => n.IsCommandMatch && n.Pattern == defaultNudge.Pattern);
            if (existingIndex < 0)
            {
                nudges.Add(defaultNudge);
            }
            else if (!string.Equals(nudges[existingIndex].Severity, "block", StringComparison.OrdinalIgnoreCase))
            {
                var existing = nudges[existingIndex];
                nudges[existingIndex] = new NudgeConfig
                {
                    Pattern = existing.Pattern,
                    Message = existing.Message,
                    Severity = "block",
                    Audience = existing.Audience,
                    Match = existing.Match
                };
            }
        }

        return nudges;
    }

    /// <summary>
    /// A dydo.json copy of the review-block nudge keeps the pattern it was written with, and the
    /// pre-DYD-736 one misses a <c>gh pr create</c> behind assignments or <c>env</c>. The guard gives
    /// such a copy the current pattern and keeps its message, severity and audience. Beside a current
    /// copy only the stricter of the two stays, the current one on a tie.
    /// </summary>
    private static void RefreshPreDyd736ReviewBlockCopies(List<NudgeConfig> nudges)
    {
        for (var i = nudges.Count - 1; i >= 0; i--)
        {
            var old = nudges[i];
            if (!old.IsCommandMatch || old.Pattern != ConfigFactory.PreDyd736ReviewBlockPattern)
                continue;
            var refreshed = new NudgeConfig
            {
                Pattern = ConfigFactory.ReviewBlockPattern,
                Message = old.Message,
                Severity = old.Severity,
                Audience = old.Audience,
                Match = old.Match
            };
            var current = nudges.FindIndex(n => n.IsCommandMatch && n.Pattern == ConfigFactory.ReviewBlockPattern);
            if (current < 0)
            {
                nudges[i] = refreshed;
                continue;
            }
            if (Strictness(old) > Strictness(nudges[current]))
                nudges[current] = refreshed;
            nudges.RemoveAt(i);
        }
    }

    // A severity other than notice or warn enforces as a block (EnforceNudge).
    private static int Strictness(NudgeConfig nudge) => nudge.Severity?.ToLowerInvariant() switch
    {
        "notice" => 0,
        "warn" => 1,
        _ => 2
    };
}
