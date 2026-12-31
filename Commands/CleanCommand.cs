namespace DynaDocs.Commands;

using System.CommandLine;
using DynaDocs.Services;

/// <summary>
/// <c>dydo clean</c>, the former name of <c>dydo archive clean</c>. It runs that command with the same arguments
/// and exit codes and says on stderr where it went, so a script that still calls it keeps working.
/// </summary>
public static class CleanCommand
{
    public static Command Create()
    {
        var output = Console.Out;
        var dependencies = new SafeDeleteDependencies();
        var archive = new Option<bool>("--archive") { Description = "Now dydo archive list" };
        var command = ArchiveCommand.Clean("clean", "Former name of dydo archive clean; still works and says so", Environment.CurrentDirectory,
            dependencies, output, parsed =>
            {
                var list = parsed.GetValue(archive);
                Console.Error.WriteLine($"dydo {(list ? "clean --archive" : "clean")} is now dydo archive {(list ? "list" : "clean")}; the old name still works.");
                return list ? new SafeDeleteService(Environment.CurrentDirectory, dependencies, output).List() : null;
            });
        command.Options.Add(archive);
        return command;
    }
}
