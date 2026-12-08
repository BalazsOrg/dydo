namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Services;
using DynaDocs.Utils;

/// <summary>
/// The guard's side of <c>dydo guard lift</c> (DR 075 §9). The lift is the user's: the guard refuses
/// it in any agent tool call, and agents may not reach its record. The record's folder is off-limits
/// in <see cref="OffLimitsService"/>; here a shell command naming that folder, or changing the folder
/// that holds it, is refused too, since a command may write a path its text names without the shell
/// analyzer seeing a file operation (git's own options among them).
/// </summary>
public static partial class GuardCommand
{
    /// <summary>
    /// Refuses a command that runs <c>dydo guard lift</c>, anywhere in a chain, pipe or subshell and
    /// through every invocation form <see cref="RunsDydo"/> reads; the lift is never an agent's to run.
    /// </summary>
    private static int? BlockIfGuardLift(string command, ShellDialect shell)
    {
        if (!RunsDydo(command, shell, IsGuardLiftInvocation, LooseGuardLiftRegex()))
            return null;

        Console.Error.WriteLine("BLOCKED: dydo guard lift is user-only. Agents cannot run it.");
        Console.Error.WriteLine("  Only the user can lift the guard, from their own terminal.");
        Console.Error.WriteLine("  Ask the user to run it if a protected file must change.");
        return ExitCodes.ToolError;
    }

    private static bool IsGuardLiftInvocation(IReadOnlyList<string> words) =>
        words.Count >= 2
        && string.Equals(words[0], "guard", StringComparison.OrdinalIgnoreCase)
        && words.Skip(1).Any(word => string.Equals(word, "lift", StringComparison.OrdinalIgnoreCase));

    private static int? BlockIfNamesLiftRecord(string command, GuardLift lift)
    {
        if (!lift.IsNamedIn(command))
            return null;

        Console.Error.WriteLine("BLOCKED: Command names the guard lift record, which is off-limits to all agents.");
        Console.Error.WriteLine($"  Path: {lift.RecordFolder}");
        Console.Error.WriteLine("  Only the user opens the guard, with dydo guard lift in their own terminal.");
        return ExitCodes.ToolError;
    }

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
