namespace DynaDocs.Commands;

using System.CommandLine;
using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

public static class GuardLiftCommand
{
    public static Command Create(TimeProvider? clock = null)
    {
        var minutesArgument = new Argument<int>("minutes")
        {
            Description = "How long the lift holds, in whole minutes"
        };

        var pathArgument = new Argument<string?>("path")
        {
            Arity = ArgumentArity.ZeroOrOne,
            DefaultValueFactory = _ => null,
            Description = "The one path to open, relative to the project root or absolute; omit it to open the whole protected tier"
        };

        var command = new Command("lift", "Open protected files for writing for a limited time (user only; agents are refused)");
        command.Arguments.Add(minutesArgument);
        command.Arguments.Add(pathArgument);
        command.SetAction(parseResult =>
            Execute(parseResult.GetValue(minutesArgument), parseResult.GetValue(pathArgument), clock ?? TimeProvider.System));

        return command;
    }

    private static int Execute(int minutes, string? path, TimeProvider clock)
    {
        if (minutes <= 0)
        {
            Console.Error.WriteLine("Error: minutes must be a positive whole number.");
            return ExitCodes.ToolError;
        }

        var cwd = Environment.CurrentDirectory;
        var configService = new ConfigService();
        var projectRoot = (path != null && Path.IsPathRooted(path)
            ? configService.GetProjectRoot(Path.GetDirectoryName(Path.GetFullPath(path)))
            : null) ?? configService.GetProjectRoot(cwd);
        if (projectRoot == null)
        {
            Console.Error.WriteLine("Error: no dydo project here (no dydo.json at or above this directory).");
            return ExitCodes.ToolError;
        }

        var target = path == null ? null : Path.GetFullPath(path, projectRoot);
        var tiers = new OffLimitsService(configService);
        tiers.LoadPatterns(projectRoot);
        var lift = GuardLift.For(projectRoot, configService, named => tiers.IsPathOffLimits(named) != null);
        if (target != null && lift.IsOffLimits(target))
        {
            Console.Error.WriteLine($"Error: {path} is off-limits; a lift never opens off-limits paths.");
            return ExitCodes.ToolError;
        }

        if (target != null)
            lift = lift.Of(target);
        var entry = lift.Open(target, minutes, clock.GetUtcNow(), cwd);
        Report(tiers, lift, target, entry, clock);
        return ExitCodes.Success;
    }

    private static void Report(OffLimitsService tiers, GuardLift lift, string? target, GuardLiftEntry entry, TimeProvider clock)
    {
        var expires = entry.Expires;
        var local = TimeZoneInfo.ConvertTime(new DateTimeOffset(expires, TimeSpan.Zero), clock.LocalTimeZone);
        Console.WriteLine("Guard lifted.");
        if (target == null)
        {
            var tier = string.Join(", ", new[] { "dydo.json" }.Concat(tiers.ProtectedPatterns).Distinct(StringComparer.OrdinalIgnoreCase));
            Console.WriteLine($"  Open: the whole protected tier ({tier}), and every path of this repository a hook asks the lift about.");
        }
        else
        {
            Console.WriteLine($"  Open: {entry.Path}");
            if (tiers.IsPathProtected(target) == null)
                Console.WriteLine("  It is not in the protected tier: the lift opens it for any hook that asks, such as the lint-config check.");
        }

        Console.WriteLine($"  Until: {local:yyyy-MM-dd HH:mm:ss zzz} local, {expires:yyyy-MM-dd HH:mm:ss} UTC");
        Console.WriteLine(lift.GitCommonDir != null
            ? "  Covers: every worktree of this repository, the main checkout included."
            : "  Covers: this checkout only (it is not in a git repository).");
        Console.WriteLine("  Off-limits paths stay closed. The lift expires on its own; nothing needs closing.");
        Console.WriteLine($"  Record: {lift.RecordPath}");
    }
}
