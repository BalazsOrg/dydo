namespace DynaDocs.Commands;

using System.CommandLine;
using DynaDocs.Services;

public static class ArchiveCommand
{
    public static Command Create() => Create(Environment.CurrentDirectory, new SafeDeleteDependencies(), Console.Out);

    internal static Command Create(string directory, SafeDeleteDependencies dependencies, TextWriter output)
    {
        var command = new Command("archive", "Remove branches and worktrees safely: archive first, restore later. One archive, one cleanup");
        foreach (var kind in new[] { "branch", "worktree" })
        {
            var target = new Argument<string>("target");
            var remote = new Option<string?>("--remote");
            var dry = new Option<bool>("--dry-run");
            var delete = new Command(kind, $"Archive and delete a {kind}. The archive lasts 30 days. This can delete the local and same-name remote branch even without --remote. Dry-run never fetches or purges.");
            delete.Arguments.Add(target); delete.Options.Add(remote); delete.Options.Add(dry);
            delete.SetAction(result => new SafeDeleteService(directory, dependencies, output).Archive(kind, result.GetValue(target)!, result.GetValue(remote), result.GetValue(dry)));
            command.Subcommands.Add(delete);
        }
        command.Subcommands.Add(Clean("clean", "Remove linked worktrees, archive uncommitted work for 90 days and keep unmerged branches. Remote branches stay. Even a dry run can ask origin for its default branch. "
            + "Busy-worktree detection: Windows and Linux only.", directory, dependencies, output, _ => null));
        var list = new Command("list", "List every archive entry and recoverable tip ref without purging");
        list.SetAction(_ => new SafeDeleteService(directory, dependencies, output).List());
        command.Subcommands.Add(list);
        var id = new Argument<string>("id");
        var branch = new Option<string?>("--branch") { Description = "Restore to a new branch name if the original already exists, or attach a detached HEAD" };
        var path = new Option<string?>("--path");
        var publish = new Option<bool>("--remote");
        var restore = new Command("restore", "Restore locally, create only; --remote recreates only the absent original same-name ref");
        restore.Arguments.Add(id); restore.Options.Add(branch); restore.Options.Add(path); restore.Options.Add(publish);
        restore.SetAction(result => new SafeDeleteService(directory, dependencies, output).Restore(result.GetValue(id)!, result.GetValue(branch), result.GetValue(path), result.GetValue(publish)));
        command.Subcommands.Add(restore);
        return command;
    }

    internal static Command Clean(string name, string description, string directory, SafeDeleteDependencies dependencies, TextWriter output,
        Func<ParseResult, int?> first)
    {
        var worktrees = new Argument<string[]>("worktree")
        {
            Arity = ArgumentArity.ZeroOrMore,
            Description = "Linked worktree to remove, by path or branch name"
        };
        var all = new Option<bool>("--all") { Description = "Every linked worktree of this repository" };
        var dry = new Option<bool>("--dry-run") { Description = "Print what would happen, including what would be archived; change nothing" };
        var command = new Command(name, description);
        command.Arguments.Add(worktrees); command.Options.Add(all); command.Options.Add(dry);
        command.SetAction(result => first(result) ?? new WorktreeCleaner(directory, dependencies, output, Console.Error)
            .Clean(result.GetValue(worktrees) ?? [], result.GetValue(all), result.GetValue(dry)));
        return command;
    }
}
