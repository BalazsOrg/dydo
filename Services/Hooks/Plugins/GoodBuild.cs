namespace DynaDocs.Services.Hooks.Plugins;

/// <summary>
/// A library's last good build: the fingerprint of the sources it was built from (<see cref="PluginSources"/>), the
/// output folder it was built into, its assembly there, and the files MSBuild read for it, which that fingerprint covers.
/// Written once the daemon has built and loaded it, in place of the one before, so a guard that only loads finds a build
/// that loads, and replaced whole, so a reader never meets half of one.
/// </summary>
internal sealed record GoodBuild(string Fingerprint, string Build, string Assembly, IReadOnlyList<string> Inputs)
{
    private const string FileName = "good-build";

    /// <summary>The good build recorded in <paramref name="state"/>; null when there is none, or none that can be read.</summary>
    public static GoodBuild? Read(string state)
    {
        try
        {
            return File.ReadAllLines(Path.Combine(state, FileName)) is [var fingerprint, var build, var assembly, .. var inputs]
                ? new GoodBuild(fingerprint, build, assembly, inputs)
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Write(string state)
    {
        var path = Path.Combine(state, FileName);
        var written = $"{path}.{Guid.NewGuid():N}";
        File.WriteAllLines(written, [Fingerprint, Build, Assembly, .. Inputs]);
        File.Move(written, path, overwrite: true);
    }
}
