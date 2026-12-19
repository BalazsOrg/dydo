namespace DynaDocs.Tests.Statechart;

/// <summary>
/// Stand-in <c>node</c> and <c>java</c> for a sandbox's PATH, so no row finds or runs the machine's
/// own. Each is a POSIX shell script that uses shell builtins only, since the sandbox PATH holds
/// nothing else. It answers its version probe with the version the row gives, logs every other
/// call's arguments to <see cref="Log"/>, prints <see cref="Answer"/> and exits 0.
/// Linux only: the Windows stand-ins belong to the Windows part of the rebuild (DYD-3326).
/// </summary>
internal static class StatechartStandInRuntimes
{
    /// <summary>A Node the spec accepts: 22.18 or later (DR 062).</summary>
    public const string CompatibleNode = "22.18.0";

    /// <summary>A Java the spec accepts: 11 or later (DR 062).</summary>
    public const string CompatibleJava = "21.0.2";

    /// <summary>What a stand-in prints for any call other than its version probe.</summary>
    public static string Answer(string runtime) => $"stand-in {runtime} ran";

    /// <summary>The file a stand-in appends each non-probe call's arguments to, one line per call.</summary>
    public static string Log(string bin, string runtime) => Path.Combine(bin, runtime + ".calls");

    /// <summary>The arguments of each non-probe call, in order; empty when it never ran.</summary>
    public static IReadOnlyList<string> Calls(string bin, string runtime) =>
        File.Exists(Log(bin, runtime)) ? File.ReadAllLines(Log(bin, runtime)) : [];

    public static string WriteNode(string bin, string version = CompatibleNode) =>
        Write(bin, "node", "--version", $"printf '%s\\n' 'v{version}'");

    // java prints its version to stderr, as the real one does.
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

    // A single-quoted shell word: every ' closes the quote, adds an escaped quote and reopens it.
    private static string Quote(string value) => "'" + value.Replace("'", "'\\''") + "'";
}
