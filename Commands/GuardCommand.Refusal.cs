namespace DynaDocs.Commands;

using System.Text;
using System.Text.Json;
using DynaDocs.Utils;

// QUIRK(Codex on PowerShell): exit 2 arrives as 1, and Codex then runs the tool, so a refusal exits 0 and decides on stdout.
public static partial class GuardCommand
{
    private static bool IsPreToolUseHook(GuardContext ctx) =>
        !ctx.HasCliArgs && (ctx.HookEventName == null || ctx.HookEventName == "PreToolUse");

    private static int Conclude(GuardContext ctx, int verdict, string reason) =>
        (verdict, IsPreToolUseHook(ctx)) switch
        {
            (ExitCodes.ToolError, true) => DecidePreToolUse("deny", reason),
            _ => verdict
        };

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
