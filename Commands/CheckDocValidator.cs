namespace DynaDocs.Commands;

using DynaDocs.Models;
using DynaDocs.Rules;
using DynaDocs.Services;
using DynaDocs.Utils;

internal static class CheckDocValidator
{
    public static ValidationResult Validate(string basePath, string? reportScope = null, string? baseRef = null)
    {
        var parser = new MarkdownParser();
        var scanner = new DocScanner(parser);
        var linkResolver = new LinkResolver();
        var typesService = new FrontmatterTypesService(basePath);

        // agents/ (and the other machine-local dirs) are excluded by the scanner's
        // scanExclude invariants - files and folders share that one mechanism.
        var allDocs = scanner.ScanDirectory(basePath);
        var allFolders = scanner.GetAllFolders(basePath);

        var docsToValidate = reportScope == null
            ? allDocs
            : allDocs.Where(d => IsInScope(d, reportScope)).ToList();
        var foldersToValidate = reportScope == null
            ? allFolders
            : allFolders.Where(f => PathContainment.Within(f, reportScope)).ToList();

        var rules = CreateRules(linkResolver, typesService);
        var result = new ValidationResult { TotalFilesChecked = docsToValidate.Count };
        result.AddRange(ExplainsCheck.Validate(docsToValidate, basePath));
        if (baseRef != null)
            result.AddRange(ExplainsCheck.Warnings(docsToValidate, basePath, baseRef)
                .Select(message => new Violation("explains", "Explains", message, ViolationSeverity.Warning)));

        foreach (var doc in docsToValidate)
        {
            foreach (var rule in rules)
            {
                result.AddRange(rule.Validate(doc, allDocs, basePath));
            }
        }

        foreach (var folder in foldersToValidate)
        {
            foreach (var rule in rules)
            {
                result.AddRange(rule.ValidateFolder(folder, allDocs, basePath));
            }
        }

        return result;
    }

    // A DocFile's path carries forward slashes (MarkdownParser), so the scope is compared in
    // that form; on Linux a backslash is a name character and must not split the two.
    internal static bool IsInScope(DocFile doc, string scope) =>
        PathContainment.Within(doc.FilePath, PathUtils.NormalizePath(scope));

    private static List<IRule> CreateRules(
        ILinkResolver linkResolver,
        IFrontmatterTypesService typesService)
    {
        return
        [
            new NamingRule(),
            new RelativeLinksRule(),
            new FrontmatterRule(typesService),
            new FutureFeatureRule(),
            new TitleRule(),
            new BrokenLinksRule(linkResolver),
            new OffLimitsRule(),
            new UncustomizedDocsRule()
        ];
    }
}
