namespace DynaDocs.Commands;

using System.CommandLine;
using System.CommandLine.Invocation;
using DynaDocs.Utils;

/// <summary>
/// A name the tree registers for help, completion and the worker lane but never runs: Program.cs takes its command
/// line over before the tree parses it. A line gets here only when Program.cs does not know it, as with another word before
/// the name, so it ran nothing and must not read as a verdict (DYD-4609).
/// </summary>
internal sealed class ForwardedCommand : Command
{
    /// <param name="programTakesHelp">Program.cs hands <c>--help</c> after this name over too, so the tree's help,
    /// which exits 0, must not answer it.</param>
    public ForwardedCommand(string name, string description, bool programTakesHelp = true) : base(name, description)
    {
        if (programTakesHelp)
            Options.Add(new Option<bool>("--help", "-h", "-?", "/h", "/?") { Hidden = true });
        Action = new Refusal(this);
    }

    private sealed class Refusal(ForwardedCommand command) : SynchronousCommandLineAction
    {
        // A missing required option or an extra word would otherwise be a parse error, whose exit 1 reads as a verdict.
        public override bool ClearsParseErrors => true;

        public override int Invoke(ParseResult parseResult)
        {
            var spelled = command.Parents.OfType<ForwardedCommand>().SingleOrDefault() is { } above
                ? $"{above.Name} {command.Name}"
                : command.Name;
            Console.Error.WriteLine($"dydo {spelled}: nothing ran. dydo could not read the call; it must start with dydo {spelled}.");
            return ExitCodes.ToolError;
        }
    }
}
