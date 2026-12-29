namespace DynaDocs.Tests.Statechart;

using System.Runtime.Versioning;

// The folders a run cannot use as its temporary directory, each made below a row's own folder.
[UnsupportedOSPlatform("windows")]
internal static class StatechartBadFolder
{
    public const string Remedy = "Set TMPDIR to the absolute path of an existing directory you can write to, with no link in it.";

    public static string Make(string kind, string root, string target)
    {
        var folder = Path.Combine(root, "bad");
        switch (kind)
        {
            case "denied": Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute); break;
            case "a file": File.WriteAllText(folder, ""); break;
            case "a link": Directory.CreateSymbolicLink(folder, target); break;
            case "missing": break;
            case "relative": return "bad";
            default: throw new ArgumentOutOfRangeException(nameof(kind), kind, "a kind of folder these rows know");
        }

        return folder;
    }
}
