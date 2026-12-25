namespace DynaDocs.Commands;

using DynaDocs.Models;
using DynaDocs.Rules;
using DynaDocs.Services;
using DynaDocs.Utils;

internal static class CheckDocValidator
{
    public static ValidationResult Validate(string basePath, IConfigService config, string? reportScope = null, string? baseRef = null)
    {
        var parser = new MarkdownParser();
        var scanner = new DocScanner(parser, config);
        var linkResolver = new LinkResolver();
        var typesService = new FrontmatterTypesService(basePath);

        // agents/ (and the other machine-local dirs) are excluded by the scanner's
        // scanExclude invariants - files and folders share that one mechanism.
        var allDocs = scanner.ScanDirectory(basePath);
        var allFolders = scanner.GetAllFolders(basePath);

        var docsToValidate = allDocs;
        var foldersToValidate = allFolders;
        if (reportScope != null)
        {
            var selection = new PathContainment.ScopeSelection(reportScope);
            docsToValidate = allDocs.Where(d => selection.Contains(d.FilePath)).ToList();
            foldersToValidate = allFolders.Where(selection.Contains).ToList();
        }

        var rules = CreateRules(linkResolver, typesService, config);
        var result = new ValidationResult { TotalFilesChecked = docsToValidate.Count };
        result.AddRange(ExplainsCheck.Validate(docsToValidate, basePath));
        result.AddRange(DecisionCitationCheck.Validate(docsToValidate, allDocs, basePath, config));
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

    private static List<IRule> CreateRules(
        ILinkResolver linkResolver,
        IFrontmatterTypesService typesService,
        IConfigService config)
    {
        return
        [
            new NamingRule(),
            new RelativeLinksRule(),
            new FrontmatterRule(typesService),
            new FutureFeatureRule(),
            new TitleRule(),
            new BrokenLinksRule(linkResolver),
            new OffLimitsRule(config: config),
            new UncustomizedDocsRule()
        ];
    }
}
