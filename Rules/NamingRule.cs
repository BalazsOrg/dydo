namespace DynaDocs.Rules;

using DynaDocs.Models;
using DynaDocs.Utils;

public class NamingRule : RuleBase
{
    public override string Name => "NamingConvention";
    public override string Description => "All file and folder names must be kebab-case";
    public override bool CanAutoFix => true;

    public override IEnumerable<Violation> Validate(DocFile doc, List<DocFile> allDocs, string basePath)
    {
        if (!PathUtils.IsKebabCase(doc.FileName))
        {
            var suggested = PathUtils.SuggestFileName(doc.FileName);
            var message = "Filename should be kebab-case";
            if (suggested != null) message += $": {suggested}";
            yield return CreateError(doc, message, suggestedFix: suggested);
        }

        var pathParts = doc.RelativePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in pathParts.SkipLast(1))
        {
            if (PathUtils.IsKebabCaseSegment(part)) continue;

            var message = $"Folder name should be kebab-case: {part}";
            var suggested = PathUtils.ToKebabCase(part.Replace('\\', '-'));
            if (PathUtils.IsKebabCaseSegment(suggested))
                message += $" -> {suggested}";

            yield return CreateError(doc, message);
        }
    }
}
