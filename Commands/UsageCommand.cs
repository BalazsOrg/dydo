namespace DynaDocs.Commands;

using System.CommandLine;
using DynaDocs.Services;
using DynaDocs.Services.Usage;
using DynaDocs.Utils;

/// <summary>
/// <c>dydo usage</c>: which provider has quota left now, and when the others come back, read through the
/// local CLIProxyAPI (DR 065 §8, DYD-1146). It writes nothing, and it takes no option that could point
/// the proxy's management key anywhere else.
/// </summary>
public static class UsageCommand
{
    public static Command Create() => Create(UsageSource.Default, TimeProvider.System);

    internal static Command Create(UsageSource source, TimeProvider clock)
    {
        var jsonOption = new Option<bool>("--json") { Description = "Print one JSON object instead of text" };
        var command = new Command("usage",
            "Show which provider has quota left now and when the others come back, read through the local CLIProxyAPI");
        command.Options.Add(jsonOption);
        command.SetAction((parseResult, ct) => RunAsync(source, clock.GetUtcNow(), parseResult.GetValue(jsonOption), ct));
        return command;
    }

    private static async Task<int> RunAsync(UsageSource source, DateTimeOffset now, bool json, CancellationToken ct)
    {
        try
        {
            if (NetworkGate.Refusal is { } refusal)
                throw new UsageUnavailableException(refusal);
            var report = new UsageReport(await UsageReader.ReadAsync(source, now, ct), now);
            Console.Write(json ? report.Json() + "\n" : report.Text());
            return ExitCodes.Success;
        }
        catch (UsageUnavailableException ex)
        {
            if (json)
                Console.WriteLine(new UsageReport([], now).Json(ex.Message));
            else
                Console.Error.WriteLine($"dydo usage: {ex.Message}");
            return ExitCodes.ToolError;
        }
    }
}
