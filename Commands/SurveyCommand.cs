namespace DynaDocs.Commands;

using System.CommandLine;
using System.Globalization;
using System.Text.Json;
using DynaDocs.Services;
using DynaDocs.Services.Map;
using DynaDocs.Services.Survey;
using DynaDocs.Utils;

/// <summary>
/// <c>dydo survey [board] &lt;project&gt;</c>: print one Project's open work, or what is free to pick up.
/// It reads through <c>dydo map</c>'s <see cref="LinearReader"/> and writes nothing anywhere.
/// </summary>
public static class SurveyCommand
{
    private const string LinearEndpoint = "https://api.linear.app/graphql";

    // dydo's usage errors exit 2, the same code as a tool error.
    private const int UsageError = ExitCodes.ToolError;

    public static Command Create()
    {
        // Zero or more, so a missing or extra argument is this command's usage error, not the parser's.
        var projectArgument = new Argument<string[]>("project")
        {
            Arity = ArgumentArity.ZeroOrMore,
            Description = "Project UUID, slugId, or Linear Project URL"
        };

        var command = new Command("survey",
            "Print what is free to pick up in one Linear Project, or with 'survey board <project>' its open work and findings. Read-only. Needs LINEAR_API_KEY.");
        command.Arguments.Add(projectArgument);
        command.SetAction((parseResult, ct) => RunAsync(
            parseResult.GetValue(projectArgument) ?? [],
            Environment.GetEnvironmentVariable("LINEAR_API_KEY"),
            // Test seam: the same fake-Linear endpoint dydo map's tests use.
            Environment.GetEnvironmentVariable("DYDO_LINEAR_ENDPOINT"),
            TimeProvider.System,
            ct));
        return command;
    }

    internal static async Task<int> RunAsync(
        string[] arguments, string? apiKey, string? endpoint, TimeProvider clock, CancellationToken ct)
    {
        if (NetworkGate.Refuses("survey"))
            return ExitCodes.ToolError;

        var board = arguments is ["board", ..];
        var projects = board ? arguments[1..] : arguments;
        if (projects is not [var argument] || ProjectReference.Parse(argument) is not { } projectId)
        {
            Console.Error.WriteLine(
                $"dydo survey [board] takes one Project UUID, slugId, or Linear Project URL; got: {string.Join(" ", arguments)}");
            return UsageError;
        }

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            Console.Error.Write(MapCommand.MissingKeyHelp);
            return ExitCodes.ToolError;
        }

        var shouldDays = BoardFindings.DefaultShouldDays;
        if (board && !TryReadShouldDays(ref shouldDays))
            return ExitCodes.ToolError;

        using var http = NetworkGate.Client();
        var reader = new LinearReader(new LinearGraphQL(
            http, new Uri(string.IsNullOrEmpty(endpoint) ? LinearEndpoint : endpoint), apiKey));
        LinearProjectRead read;
        try
        {
            if (board)
            {
                var snapshot = await reader.ReadBoardAsync(projectId, ct);
                Console.WriteLine(SurveyBoard.Render(snapshot, shouldDays, clock.GetUtcNow()));
                return ExitCodes.Success;
            }

            read = await reader.ReadProjectAsync(projectId, ct);
        }
        catch (MapApiException ex)
        {
            // The reader names what failed: an unknown Project (a usage error, the same exit 2), a ticket
            // gone mid-read, a refused key, an HTTP failure or no answer.
            Console.Error.WriteLine($"dydo survey: {ex.Message}");
            return ExitCodes.ToolError;
        }
        catch (Exception ex) when (ex is KeyNotFoundException or InvalidOperationException)
        {
            // Linear answered, but not in the shape the queries ask for.
            Console.Error.WriteLine($"dydo survey: Linear sent an unexpected response: {ex.Message}");
            return ExitCodes.ToolError;
        }

        var findings = SurveyRules.Find(read);
        var time = clock.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
        Console.WriteLine($"dydo survey {read.Project} {time}: {findings.Count} findings");
        foreach (var finding in findings)
            Console.WriteLine(finding);
        return ExitCodes.Success;
    }

    // The nearest dydo.json may set the threshold; a run outside any project takes the default.
    private static bool TryReadShouldDays(ref int days)
    {
        try
        {
            days = new ConfigService().LoadConfig()?.Survey?.ShouldDays ?? days;
            if (days > 0)
                return true;
            Console.Error.WriteLine($"dydo survey: survey.shouldDays in dydo.json is {days}; it must be a positive whole number.");
            return false;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"dydo survey: dydo.json cannot be read: {ex.Message}");
            return false;
        }
    }
}
