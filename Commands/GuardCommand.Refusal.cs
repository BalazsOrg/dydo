namespace DynaDocs.Commands;

using System.Text;
using System.Text.Json;
using DynaDocs.Utils;

// QUIRK(Codex on PowerShell): exit 2 arrives as 1, and Codex then runs the tool, so a refusal exits 0 and decides on stdout.
public static partial class GuardCommand
{
    // `dydo guard` is wired to PreToolUse only; a payload naming no event is still that hook.
    private static bool IsPreToolUseHook(GuardContext ctx) =>
        !ctx.HasCliArgs && (ctx.HookEventName == null || ctx.HookEventName == "PreToolUse");

    /// <summary>
    /// Turns a verdict into the guard's answer: a PreToolUse block becomes a deny decision on
    /// stdout; anywhere else it keeps exit 2.
    /// </summary>
    private static int Conclude(GuardContext ctx, int verdict, string reason) =>
        (verdict, IsPreToolUseHook(ctx)) switch
        {
            (ExitCodes.ToolError, true) => DecidePreToolUse("deny", reason),
            _ => verdict
        };

    /// <summary>
    /// Writes the <paramref name="decision"/> carrying <paramref name="reason"/> to stdout and returns
    /// exit 0. The default encoder escapes every non-ASCII character, so PowerShell 5.1 re-encoding
    /// the passed-through stdout cannot corrupt the object.
    /// </summary>
    private static int DecidePreToolUse(string decision, string reason)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteStartObject("hookSpecificOutput");
            json.WriteString("hookEventName", "PreToolUse");
            json.WriteString("permissionDecision", decision);
            json.WriteString("permissionDecisionReason", reason.Trim());
            json.WriteEndObject();
            json.WriteEndObject();
        }

        Console.Out.WriteLine(Encoding.UTF8.GetString(buffer.ToArray()));
        return ExitCodes.Success;
    }
}
