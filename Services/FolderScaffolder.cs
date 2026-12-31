namespace DynaDocs.Services;

public class FolderScaffolder : IFolderScaffolder
{
    private static readonly string[] EmptyFolders =
    [
        "project/releases",
        "_system/.local",
        "_assets"
    ];

    public void Scaffold(string basePath)
    {
        foreach (var folder in EmptyFolders)
            Directory.CreateDirectory(Path.Combine(basePath, folder));

        Directory.CreateDirectory(Path.Combine(basePath, "agents", "workspace"));

        ScaffoldTree.WriteDydoTree(basePath);
    }
}
