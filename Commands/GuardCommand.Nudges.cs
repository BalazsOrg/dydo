namespace DynaDocs.Commands;

using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

public static partial class GuardCommand
{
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

    private static Match? FirstUnclearedMatch(Regex pattern, string command, NudgeMatching matching, Func<int, string?> bodyAt) =>
        RunningMatches(pattern, command, matching)
            .FirstOrDefault(running => bodyAt(running.Launch) is not { } body
                || matching.Match(pattern, running.Match.Value + "\n" + body) is { Success: true, Index: 0 })
            .Match;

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

    private static readonly ConcurrentDictionary<string, Regex?> CompiledNudges = new(StringComparer.Ordinal);

    internal static Action<string>? NudgeCompiling { get; set; }

    private static bool MayMatchNudge(string pattern, string command) =>
        RequiredText.MayMatch(command, ConfigFactory.DefaultNudges.Find(nudge => nudge.Pattern == pattern)?.Required ?? []);

    private static Regex? CompiledNudge(string pattern) => CompiledNudges.GetOrAdd(pattern, CompileNudgePattern);

    private static Regex? CompileNudgePattern(string pattern)
    {
        NudgeCompiling?.Invoke(pattern);
        try
        {
            if (ConfigFactory.DefaultNudges.Any(nudge => nudge.Pattern == pattern) && !LookaroundRegex().IsMatch(pattern))
            {
                try { return new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.NonBacktracking, NudgeMatchTimeout); }
                catch (NotSupportedException) { }
            }
            return new Regex(pattern, RegexOptions.IgnoreCase, NudgeMatchTimeout);
        }
        catch (ArgumentException) { return null; }
    }

    [GeneratedRegex(@"\(\?<?[=!]")]
    private static partial Regex LookaroundRegex();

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

    private readonly record struct WarnStep(NudgeConfig Nudge, Match Match, string MarkerName, string RetryHint);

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

    internal static string CommandWarnMarkerName(string pattern, string command)
    {
        var normalised = Regex.Replace(command, "[ \t\r\n]+", " ").Trim(' ');
        var bytes = SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(normalised));
        return $".nudge-{ComputeNudgeHash(pattern)}-{Convert.ToHexString(bytes)[..16].ToLowerInvariant()}";
    }

    private static readonly HashSet<string> StaleNudgeMessages =
    [
        "Open-ended Bash poll-loop detected. Prefer a bounded for i in {1..30}; do ...; sleep 1; done, or `gh run watch`, or `dydo wait` for dydo-native waits. Open-ended polls have caused agent crashes (issue 0177).",
        "Use dydo worktree commands instead of git worktree directly.",
        "Use dydo worktree cleanup instead of deleting worktree directories directly.",
        "dydo worktree merge --force bypasses the pre-merge safety check and WILL destroy uncommitted files. If the list shown was only generated artifacts (under 'N generated artifacts ignored'), --force is safe. If any source/test/task files were listed as suspicious, commit them first - re-run to proceed anyway.",
        "Tier-1 agents are managers (Decision 026): delegate implementation to a run-sprint workflow unless this change is trivial. Rule of thumb: if it needs a reviewer, it needs a workflow.",
    ];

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

    private static int Strictness(NudgeConfig nudge) => nudge.Severity?.ToLowerInvariant() switch
    {
        "notice" => 0,
        "warn" => 1,
        _ => 2
    };
}
