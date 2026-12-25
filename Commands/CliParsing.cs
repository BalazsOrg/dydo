namespace DynaDocs.Commands;

using System.CommandLine;
using DynaDocs.Utils;

/// <summary>
/// The one way dydo parses its command line. System.CommandLine reads an argument that starts
/// with '@' as a response-file reference, so a guard <c>--command</c> text such as a PowerShell
/// here-string (<c>@'...'@</c>) exited 1 with "Response file not found" instead of getting a
/// verdict, and a hook host may treat exit 1 as a non-blocking error. No dydo command documents
/// response files, so a leading '@' is text everywhere (DYD-675).
/// <para>System.CommandLine also drops a first word that is the root command's own name, or a path ending in it,
/// and runs what follows. The guard's hook judges the words as written, so <c>dydo dydo guard lift 5</c> passed it
/// and ran. Such a call runs nothing here (DYD-4705).</para>
/// </summary>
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
