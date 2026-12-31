namespace DynaDocs.Commands;

using System.CommandLine;

public static class HelpCommand
{
    public static Command Create()
    {
        var command = new Command("help", "Display help information");
        command.SetAction(_ =>
        {
            PrintHelp();
            return 0;
        });
        return command;
    }

    public static void PrintHelp()
    {
        Console.WriteLine("DynaDocs (dydo) - Durable project knowledge and native skills for AI coding assistants.");
        Console.WriteLine();
        Console.WriteLine("Setup Commands:");
        Console.WriteLine("  init <integration>     Initialize DynaDocs (claude, codex, all, none)");
        Console.WriteLine("  init <int> --join      Join existing project as new team member");
        Console.WriteLine("  adopt <version>        Record the dydo release the project adopted (dydoVersion)");
        Console.WriteLine();
        Console.WriteLine("Documentation Commands:");
        Console.WriteLine("  check [path]           Validate docs, report violations");
        Console.WriteLine("  check --root <dir>     Check another project (graph, validate also take --root)");
        Console.WriteLine("  fix [path]             Auto-fix issues where possible");
        Console.WriteLine("  index [path]           Regenerate index.md from structure");
        Console.WriteLine("  graph <file>           Show graph connections for a file");
        Console.WriteLine("  graph stats [--top N]  Show top docs by incoming links");
        Console.WriteLine();
        Console.WriteLine("Linear Commands:");
        Console.WriteLine("  map [--no-browser]     Serve a read-only map of a Linear Project on localhost");
        Console.WriteLine("  survey <project>       What is free to pick up in a Linear Project; 'survey board' for its open work");
        Console.WriteLine();
        Console.WriteLine("Workspace Commands:");
        Console.WriteLine("  guard                  Check if action is allowed (for hooks)");
        Console.WriteLine("  guard lift <minutes> [path]");
        Console.WriteLine("                         Open one protected path, or the protected tier, for writing until it expires (user only)");
        Console.WriteLine("  mode show              List this machine's mode flags (overnight)");
        Console.WriteLine("  mode set <flag> <val>  Set a mode flag, e.g. mode set overnight on");
        Console.WriteLine("  archive clean <w>...  Remove linked worktrees, keep uncommitted work for 90 days and leave unmerged branches");
        Console.WriteLine("  archive clean --all   Every linked worktree (--dry-run first)");
        Console.WriteLine("  archive branch <name> Delete the local and same-name remote branch and keep a 30-day archive");
        Console.WriteLine("  archive worktree <p>  Archive files and index for 30 days and remove the linked worktree");
        Console.WriteLine("                        This can delete its local and same-name remote branch even without --remote");
        Console.WriteLine("  archive list          List every archive entry and recovery ref; --dry-run on deletion changes nothing");
        Console.WriteLine("  archive restore <id>  Restore locally; --branch/--path choose new names; --remote creates absent original ref");
        Console.WriteLine("  clean                  Former name of archive clean; still works");
        Console.WriteLine("  pr-ready [path]        Check a PR can be opened: clean tree, HEAD pushed (--body checks the body; --opening before review)");
        Console.WriteLine("  token-limit [path]     Gate files changed against --base at 5k tokens; without it, report the whole tree");
        Console.WriteLine("  merge <pr> --match-head-commit <sha> --match-base-commit <sha>");
        Console.WriteLine("                         Merge a reviewed PR into its feature/* branch, or a two-way one into the default branch (--dry-run checks only)");
        Console.WriteLine();
        Console.WriteLine("Validation Commands:");
        Console.WriteLine("  validate               Validate local configuration and nudges");
        Console.WriteLine("  code-check [args]      Run the project's check runner, testing.runner in dydo.json");
        Console.WriteLine("  test [args]            Run dytest run [args]; needs DYTEST on PATH");
        Console.WriteLine("  test gate [args]       Run dytest gate [args]");
        Console.WriteLine("  test dashboard [args]  Run dytest dashboard [args]");
        Console.WriteLine("  statechart             Check a TLA+ model or save its prerequisite installation plan");
        Console.WriteLine("  statechart resume      Install locked prerequisites and continue a saved request");
        Console.WriteLine("  statechart doctor      Inspect installed statechart assets and local prerequisites offline");
        Console.WriteLine("  statechart install-skill Install matching statechart skill into an explicit project");
        Console.WriteLine();
        Console.WriteLine("Utility:");
        Console.WriteLine("  usage [--json]         Show which provider has quota left now and when the others come back");
        Console.WriteLine("  completions <shell>    Generate shell completions (bash, zsh, powershell)");
        Console.WriteLine("  version                Display version information");
        Console.WriteLine("  help                   Display this help");
        Console.WriteLine();
        Console.WriteLine("Exit codes:");
        Console.WriteLine("  0 - Success / Action allowed");
        Console.WriteLine("  1 - Validation errors found");
        Console.WriteLine("  2 - Tool error / Action blocked");
        Console.WriteLine();
        Console.WriteLine("For detailed command reference, see: ./dydo/reference/dydo-commands.md");
    }
}
