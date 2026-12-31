namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

public class DocScanner : IDocScanner
{
    private readonly IMarkdownParser _parser;
    private readonly IConfigService _configService;

    public DocScanner(IMarkdownParser parser, IConfigService? configService = null)
    {
        _parser = parser;
        _configService = configService ?? new ConfigService();
    }

    internal static readonly EnumerationOptions ScanOptions = new()
    {
        RecurseSubdirectories = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = false
    };

    internal bool Excluded(string root, string path) =>
        IsExcluded(root, Path.GetRelativePath(root, path) + (Directory.Exists(path) ? "/" : ""), GetScanExcludes(root));

    public List<DocFile> ScanDirectory(string path)
    {
        var docs = new List<DocFile>();
        var mdFiles = Directory.GetFiles(path, "*.md", ScanOptions);
        var excludes = GetScanExcludes(path);

        foreach (var file in mdFiles)
        {
            if (IsExcluded(path, Path.GetRelativePath(path, file), excludes))
                continue;

            docs.Add(_parser.Parse(file, path));
        }

        return docs;
    }

    public List<string> GetAllFolders(string path)
    {
        var excludes = GetScanExcludes(path);
        var folders = new List<string> { path };
        foreach (var dir in Directory.GetDirectories(path, "*", ScanOptions))
        {
            if (!IsExcluded(path, Path.GetRelativePath(path, dir) + "/", excludes))
                folders.Add(dir);
        }
        return folders;
    }

    private List<string> GetScanExcludes(string basePath)
    {
        var merged = new List<string>(ConfigFactory.DydoInternalScanExclude);

        var config = _configService.LoadConfig(basePath);
        if (config == null)
            return merged;

        foreach (var entry in config.ScanExclude)
        {
            if (string.IsNullOrWhiteSpace(entry))
                continue;
            if (merged.Contains(entry))
                continue;
            merged.Add(entry);
        }

        return merged;
    }

    private static bool IsExcluded(string root, string relativePath, List<string> excludes)
    {
        var relative = relativePath.Replace(Path.DirectorySeparatorChar, '/');
        foreach (var prefix in excludes)
        {
            if (relative.StartsWith(prefix, StringComparison.Ordinal))
                return true;
            if (!relative.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;

            var configuredSpelling = prefix + relative[prefix.Length..];
            if (PathContainment.ScopeSame(Path.Combine(root, relative), Path.Combine(root, configuredSpelling)))
                return true;
        }
        return false;
    }
}
