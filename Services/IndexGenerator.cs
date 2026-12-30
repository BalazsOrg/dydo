namespace DynaDocs.Services;

using System.Text;
using DynaDocs.Models;

public class IndexGenerator : IIndexGenerator
{
    public string Generate(List<DocFile> docs, string basePath) => Render(docs, null);

    // 3.5 and 3.6 used the same template. Recover the old section choices from the page,
    // then require an exact rendering even if the project's folders have since changed.
    internal static bool IsLegacyIndex(string text) =>
        text.ReplaceLineEndings() == Render([], text);

    private static string Render(List<DocFile> docs, string? legacy)
    {
        var sb = new StringBuilder();

        sb.AppendLine("---");
        sb.AppendLine("area: general");
        sb.AppendLine("type: hub");
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("# DynaDocs Index");
        sb.AppendLine();
        sb.AppendLine("This is the entry point for AI agents and humans exploring the DynaDocs documentation.");
        sb.AppendLine();
        sb.AppendLine("## How to Navigate");
        sb.AppendLine();
        var step = 1;
        if (legacy != null || docs.Any(d => d.RelativePath == "understand/about.md"))
            sb.AppendLine($"{step++}. Start with [About This Project](./understand/about.md) if you're new");
        sb.AppendLine($"{step++}. Browse by purpose below");
        if (legacy != null)
            sb.AppendLine("3. Use the [Glossary](./glossary.md) for term definitions");
        else if (docs.Any(d => d.RelativePath == "glossary.md"))
            sb.AppendLine($"{step}. For term definitions, start at the root [Glossary](./glossary.md), then read only the area glossaries it lists that your work touches, by the `domain-modeling` skill's \"Which glossaries to read\"");
        sb.AppendLine();
        sb.AppendLine("## Documentation Sections");
        sb.AppendLine();

        var topLevelHubs = new (string folder, string heading, string linkText, string description)[]
        {
            ("understand", "Understand - What Things Are", "Understanding the Platform", "Core concepts, domain knowledge, architecture"),
            ("guides", "Guides - How to Do Things", "Development Guides", "Task-oriented guides for backend, frontend, microservices"),
            ("reference", "Reference - Specs and Lookups", "Reference Documentation", "API specs, configuration, tool documentation"),
            ("project", "Project - How We Work", "Project Meta", "Decisions, pitfalls, changelog, docs system")
        };

        foreach (var (folder, heading, linkText, description) in topLevelHubs)
        {
            var sectionPath = $"./{folder}/_{folder}.md";
            var sectionExists = legacy?.Contains(sectionPath, StringComparison.Ordinal) ?? docs.Any(d => d.RelativePath == $"{folder}/_{folder}.md");
            var folderExists = legacy?.Contains(description, StringComparison.Ordinal) ?? docs.Any(d => d.RelativePath.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase));

            sb.AppendLine($"### {heading}");
            if (sectionExists)
            {
                sb.AppendLine($"[{linkText}]({sectionPath}) - {description}");
            }
            else if (folderExists)
            {
                sb.AppendLine(description);
            }
            else
            {
                sb.AppendLine($"*{folder}/ folder not found*");
            }
            sb.AppendLine();
        }

        return sb.ToString();
    }
}
