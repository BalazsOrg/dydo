namespace DynaDocs.Utils;

using System.Reflection;

/// <summary>
/// One source for what `dydo version` prints and a fresh init records, so the two cannot drift.
/// </summary>
public static class DydoVersion
{
    public static string Current { get; } = Read(typeof(DydoVersion).Assembly);

    /// <summary>
    /// The running build, for a record that outlives it: two builds can share a version, so it adds the
    /// compiler's own id of the assembly's content and the commit it was built from.
    /// </summary>
    public static string Build { get; } = BuildDescription();

    private static string BuildDescription() =>
        $"{Current}; build {typeof(DydoVersion).Module.ModuleVersionId}; commit {Commit(typeof(DydoVersion).Assembly) ?? "unknown"}";

    private static string Read(Assembly assembly) =>
        assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? assembly.GetName().Version?.ToString(3)
        ?? "1.0.0";

    private static string? Commit(Assembly assembly) =>
        assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(entry => entry.Key == "SourceCommit")?.Value;
}
