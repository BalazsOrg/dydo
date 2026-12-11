namespace DynaDocs.Services.Hooks;

/// <summary>
/// A project's own hooks (DR 075 §6): each <see cref="HookDeclarationFile"/> in <c>hooks/common/</c>, then
/// in every other folder of <c>hooks/</c>, one per stack, each in name order. A stack folder that exists
/// is adopted. A project without <c>hooks/</c> pays one directory lookup.
/// </summary>
public static class ProjectHooks
{
    public const string FolderName = "hooks";
    public const string CommonFolder = "common";

    public static IReadOnlyList<IHook> Find(string projectRoot)
    {
        var hooks = Path.Combine(projectRoot, FolderName);
        if (!Directory.Exists(hooks))
            return [];
        return [.. Directory.GetDirectories(hooks)
            .OrderBy(folder => Path.GetFileName(folder) != CommonFolder)
            .ThenBy(folder => folder, StringComparer.Ordinal)
            .SelectMany(folder => Directory.GetFiles(folder, "*" + HookDeclarationFile.Suffix).Order(StringComparer.Ordinal))
            .Select(HookDeclarationFile.Read)];
    }
}
