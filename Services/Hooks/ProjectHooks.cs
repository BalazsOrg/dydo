namespace DynaDocs.Services.Hooks;

/// <summary>
/// A project's own hooks (DR 075 §6): each <see cref="HookDeclarationFile"/> in <c>hooks/common/</c>, then
/// in every other folder of <c>hooks/</c>, one per stack, each in name order. A stack folder that exists
/// is adopted. A project without <c>hooks/</c> pays one directory lookup. A folder that cannot be listed
/// is a broken hook of its own, <c>&lt;folder&gt;/*</c> (<c>*/*</c> for <c>hooks/</c> itself), and every
/// other hook is still found.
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

        string[] folders;
        try
        {
            folders = Directory.GetDirectories(hooks);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [Unreadable("*", hooks, ex)];
        }

        return [.. folders
            .OrderBy(folder => Path.GetFileName(folder) != CommonFolder)
            .ThenBy(folder => folder, StringComparer.Ordinal)
            .SelectMany(Declared)];
    }

    private static IEnumerable<IHook> Declared(string folder)
    {
        try
        {
            return [.. Directory.GetFiles(folder, "*" + HookDeclarationFile.Suffix)
                .Order(StringComparer.Ordinal)
                .Select(HookDeclarationFile.Read)];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [Unreadable(Path.GetFileName(folder), folder, ex)];
        }
    }

    private static UnreadableHook Unreadable(string folder, string path, Exception fault) =>
        new(folder + "/*", $"{path} cannot be listed: {fault.Message}");
}
