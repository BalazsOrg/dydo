namespace DynaDocs.Rules;

using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

public class OffLimitsRule : RuleBase
{
    public override string Name => "OffLimitsValidation";
    public override string Description => "Validates that literal paths in files-off-limits.md exist";

    private readonly IOffLimitsService _offLimitsService;

    private readonly IConfigService _configService;

    public OffLimitsRule(IOffLimitsService? offLimitsService = null, IConfigService? config = null)
    {
        _offLimitsService = offLimitsService ?? new OffLimitsService();
        _configService = config ?? new ConfigService();
    }

    public override IEnumerable<Violation> ValidateFolder(string folderPath, List<DocFile> allDocs, string basePath)
    {
        var dydoRoot = _configService.GetDydoRoot(basePath);

        var normalizedFolderPath = Path.GetFullPath(folderPath).TrimEnd(Path.DirectorySeparatorChar);
        var normalizedDydoRoot = Path.GetFullPath(dydoRoot).TrimEnd(Path.DirectorySeparatorChar);

        if (!normalizedFolderPath.Equals(normalizedDydoRoot, StringComparison.OrdinalIgnoreCase))
            yield break;

        var projectRoot = _configService.GetProjectRoot(basePath) ?? basePath;
        var file = PathUtils.DocumentPath(Path.GetRelativePath(projectRoot, Path.Combine(dydoRoot, OffLimitsService.OffLimitsFileName)));
        if (!_offLimitsService.OffLimitsFileExists(basePath))
        {
            yield return new Violation(
                file,
                Name,
                "files-off-limits.md not found. Run 'dydo init claude' to create it.",
                ViolationSeverity.Warning
            );
            yield break;
        }

        _offLimitsService.LoadPatterns(basePath);

        var formatIssues = _offLimitsService.ValidateFormat(basePath);
        foreach (var issue in formatIssues)
        {
            yield return new Violation(
                file,
                Name,
                issue.Message,
                issue.IsError ? ViolationSeverity.Error : ViolationSeverity.Warning
            );
        }

        var missingPaths = _offLimitsService.ValidateLiteralPaths(projectRoot);

        foreach (var path in missingPaths)
        {
            yield return new Violation(
                file,
                Name,
                $"Literal path in off-limits file does not exist: {path}",
                ViolationSeverity.Warning
            );
        }
    }
}
