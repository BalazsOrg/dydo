namespace DynaDocs.Tests.Statechart;

internal static class StatechartStandInRuntimes
{
    public const string CompatibleNode = "22.18.0";

    public const string CompatibleJava = "21.0.2";

    public static string Answer(string runtime) => $"stand-in {runtime} ran";

    public static string Log(string bin, string runtime) => Path.Combine(bin, runtime + ".calls");

    public static IReadOnlyList<string> Calls(string bin, string runtime) =>
        File.Exists(Log(bin, runtime)) ? File.ReadAllLines(Log(bin, runtime)) : [];

    public static string WriteNode(string bin, string version = CompatibleNode) =>
        Write(bin, "node", "--version", $"printf '%s\\n' 'v{version}'");

    public static string WriteJava(string bin, string version = CompatibleJava) =>
        Write(bin, "java", "-version", $"printf '%s\\n' 'openjdk version \"{version}\"' >&2");

    private static string Write(string bin, string runtime, string probe, string version)
    {
        if (OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("The statechart stand-in runtimes are POSIX scripts.");
        Directory.CreateDirectory(bin);
        var path = Path.Combine(bin, runtime);
        var log = Quote(Log(bin, runtime));
        File.WriteAllText(path,
            "#!/bin/sh\n" +
            $"if [ \"$1\" = '{probe}' ]; then {version}; exit 0; fi\n" +
            $"printf '%s\\n' \"$*\" >> {log}\n" +
            $"printf '%s\\n' '{Answer(runtime)}'\n" +
            "exit 0\n");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    private static string Quote(string value) => "'" + value.Replace("'", "'\\''") + "'";
}
