namespace DynaDocs.Commands;

using DynaDocs.Models;
using DynaDocs.Rules;
using DynaDocs.Services;
using DynaDocs.Utils;

internal static class CheckDocValidator
{
    public static ValidationResult Validate(string basePath, IConfigService config, string directory, string? reportScope, string? baseRef)
    {
        var parser = new MarkdownParser();
        var scanner = new DocScanner(parser, config);
        var linkResolver = new LinkResolver();
        var typesService = new FrontmatterTypesService(basePath);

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

        var rules = CreateRules(linkResolver, typesService, config, DocsFolder.ProjectDirectory(directory));
        var result = new ValidationResult { TotalFilesChecked = docsToValidate.Count };
        result.AddRange(ExplainsCheck.Validate(docsToValidate, basePath));
        result.AddRange(DecisionCitationCheck.Validate(docsToValidate, allDocs, basePath, config));
        if (baseRef != null)
            result.AddRange(ExplainsCheck.Warnings(docsToValidate, basePath, directory, baseRef)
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
        IConfigService config,
        string projectRoot)
    {
        return
        [
            new NamingRule(),
            new RelativeLinksRule(),
            new FrontmatterRule(typesService),
            new FutureFeatureRule(),
            new TitleRule(),
            new BrokenLinksRule(linkResolver, projectRoot),
            new OffLimitsRule(config: config),
            new UncustomizedDocsRule()
        ];
    }
}
