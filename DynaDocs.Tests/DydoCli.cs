namespace DynaDocs.Tests;

using DynaDocs.Commands;

public static class DydoCli
{
    public static (int Code, string Stdout, string Stderr) Run(params string[] args) =>
        ConsoleCapture.All(() => CliParsing.Parse(DydoRootCommand.Create(), args).Invoke());

    public static (int Code, string Output) RunCombined(params string[] args)
    {
        var (code, stdout, stderr) = Run(args);
        return (code, stdout + stderr);
    }
}
