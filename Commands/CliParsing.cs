namespace DynaDocs.Commands;

using System.CommandLine;
using DynaDocs.Utils;

// QUIRK(System.CommandLine): it opens a word that starts with @ as a file, and drops a first word that is the program's own name.
public static class CliParsing
{
    public static ParseResult Parse(Command command, string[] args) =>
        DropsFirstWord(command, args) ? Refusal(command, args[0]).Parse([]) : ParseWords(command, args);

    private static ParseResult ParseWords(Command command, string[] args) =>
        command.Parse(args, new ParserConfiguration { ResponseFileTokenReplacer = null });

    // Asked of the library, so its rule is written nowhere else: only a dropped word leaves no token.
    private static bool DropsFirstWord(Command command, string[] args) =>
        args.Length > 0 && ParseWords(command, args[..1]).Tokens.Count == 0;

    private static Command Refusal(Command command, string word)
    {
        var refusal = new Command("refusal");
        refusal.SetAction(_ =>
        {
            Console.Error.WriteLine($"dydo: nothing ran. '{word}' only repeats the name {command.Name}; write {command.Name} once, directly followed by the command.");
            return ExitCodes.ToolError;
        });
        return refusal;
    }
}
