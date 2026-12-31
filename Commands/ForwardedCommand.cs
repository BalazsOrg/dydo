namespace DynaDocs.Commands;

using System.CommandLine;
using System.CommandLine.Invocation;
using DynaDocs.Utils;

internal sealed class ForwardedCommand : Command
{
    public ForwardedCommand(string name, string description, bool programTakesHelp = true) : base(name, description)
    {
        if (programTakesHelp)
            Options.Add(new Option<bool>("--help", "-h", "-?", "/h", "/?") { Hidden = true });
        Action = new Refusal(this);
    }

    private sealed class Refusal(ForwardedCommand command) : SynchronousCommandLineAction
    {
        public override bool ClearsParseErrors => true;

        public override int Invoke(ParseResult parseResult)
        {
            var spelled = command.Parents.OfType<ForwardedCommand>().SingleOrDefault() is { } above
                ? $"{above.Name} {command.Name}"
                : command.Name;
            Console.Error.WriteLine($"dydo {spelled}: nothing ran. dydo could not read the call.");
            return ExitCodes.ToolError;
        }
    }
}
