namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Services;

/// <summary>
/// The skill-credit nudge (DYD-1852): an agent reads every line of a skill it loads, so credits for
/// borrowed material live in <c>third-party-notices/</c>, never in a skill. A <c>git commit</c> that
/// would add a credit line to a file under the repository's <c>skills/</c> meets a warn: it blocks once
/// and the same command, retried, passes. The line's <c>git add</c> and <c>git commit</c> calls are
/// found with the merge routes' shell reading (<see cref="PrCallScanner.FindStagingCalls"/>); what each
/// commit would add is worked out offline by <see cref="SkillCreditReader"/>.
/// </summary>
public static partial class GuardCommand
{
    /// <summary>The warn's identity: its pass-through marker is keyed by it and by the command.</summary>
    internal const string SkillCreditKey = "dydo:skill-credit-line";

    private const int SkillCreditExamples = 3;

    internal static WarnStep? SkillCreditWarn(string command, IReadOnlyList<string>? argv, string? cwd, ShellDialect shell, GuardEnv env)
    {
        var calls = argv != null ? PrCallScanner.FindStagingCallsInArgv(argv) : PrCallScanner.FindStagingCalls(command, shell);
        if (!calls.Any(c => c.Kind == GitStagingKind.Commit))
            return null;

        var found = SkillCreditReader.Find(calls, CallDirectory(cwd, env));
        if (found.Count == 0)
            return null;

        var examples = string.Join("\n", found.Take(SkillCreditExamples).Select(f => $"    {f.Path}: {f.Line.Trim()}"));
        var more = found.Count > SkillCreditExamples ? $"\n    and {found.Count - SkillCreditExamples} more" : "";
        var nudge = new NudgeConfig
        {
            Pattern = SkillCreditKey,
            Severity = "warn",
            Message = "This commit adds a credit line to a skill. An agent reads every line of a skill it loads, so a skill "
                + "carries no credits: put each one in its upstream's file under third-party-notices/ (repository, "
                + "skill, commit, license) and delete the line from the skill.\n" + examples + more,
        };
        return new WarnStep(nudge, Match.Empty, CommandWarnMarkerName(SkillCreditKey, command),
            "Run the same command again to proceed anyway.");
    }
}
