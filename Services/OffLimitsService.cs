namespace DynaDocs.Services;

using System.Text.RegularExpressions;
using DynaDocs.Utils;

public class OffLimitsService : IOffLimitsService
{
    public const string OffLimitsFileName = "files-off-limits.md";

    private List<string> _patterns = [];
    private List<Regex> _compiledPatterns = [];
    private List<string> _whitelistPatterns = [];
    private List<Regex> _whitelistCompiled = [];
    private List<string> _protectedPatterns = [];
    private List<Regex> _protectedCompiled = [];
    private string? _basePath;
    private readonly IConfigService _configService;

    public IReadOnlyList<string> Patterns => _patterns.AsReadOnly();
    public IReadOnlyList<string> WhitelistPatterns => _whitelistPatterns.AsReadOnly();
    public IReadOnlyList<string> ProtectedPatterns => _protectedPatterns.AsReadOnly();

    public OffLimitsService(IConfigService? configService = null)
    {
        _configService = configService ?? new ConfigService();
    }

    private static readonly (string Pattern, Regex Compiled)[] SystemOffLimits =
    [
        ("dydo/_system/**", CompileGlobToRegex("dydo/_system/**")),
    ];

    private static readonly (string Pattern, Regex Compiled)[] SystemProtected =
    [
        ("dydo.json", CompileGlobToRegex("dydo.json")),
    ];

    public void LoadPatterns(string? basePath = null)
    {
        _basePath = basePath ?? Environment.CurrentDirectory;
        _patterns.Clear();
        _compiledPatterns.Clear();
        _whitelistPatterns.Clear();
        _whitelistCompiled.Clear();
        _protectedPatterns.Clear();
        _protectedCompiled.Clear();

        var offLimitsPath = GetOffLimitsPath(_basePath);
        if (offLimitsPath == null)
            return;

        string content;
        try
        {
            content = File.ReadAllText(offLimitsPath);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return;
        }
        var (patterns, whitelist, protectedPaths) = ParseSections(content);

        _patterns = patterns;
        _compiledPatterns = _patterns.Select(CompileGlobToRegex).ToList();
        _whitelistPatterns = whitelist;
        _whitelistCompiled = _whitelistPatterns.Select(CompileGlobToRegex).ToList();
        _protectedPatterns = protectedPaths;
        _protectedCompiled = _protectedPatterns.Select(CompileGlobToRegex).ToList();
    }

    public bool OffLimitsFileExists(string? basePath = null)
    {
        var path = GetOffLimitsPath(basePath ?? _basePath ?? Environment.CurrentDirectory);
        return path != null && File.Exists(path);
    }

    public string? IsPathOffLimits(string path)
    {
        var normalizedPath = PathUtils.NormalizeForPattern(RelativizeToProjectRoot(path));

        foreach (var (pattern, compiled) in SystemOffLimits)
        {
            if (compiled.IsMatch(normalizedPath))
                return pattern;
        }

        if (FindMatchingPattern(normalizedPath, _whitelistPatterns, _whitelistCompiled) != null)
            return null;

        return FindMatchingPattern(normalizedPath, _patterns, _compiledPatterns);
    }

    public string? IsPathProtected(string path)
    {
        var normalizedPath = PathUtils.NormalizeForPattern(RelativizeToProjectRoot(path));

        foreach (var (pattern, compiled) in SystemProtected)
        {
            if (compiled.IsMatch(normalizedPath))
                return pattern;
        }

        return FindMatchingPattern(normalizedPath, _protectedPatterns, _protectedCompiled);
    }

    private string RelativizeToProjectRoot(string path)
    {
        if (!Path.IsPathRooted(path))
            return path;

        var basePath = _basePath ?? Environment.CurrentDirectory;
        var root = PathUtils.GetMainProjectRoot(basePath) ?? _configService.GetProjectRoot(basePath);
        if (root == null)
            return path;

        var relative = Path.GetRelativePath(root, path);
        var firstSegment = relative.Replace('\\', '/').Split('/', 2)[0];
        if (Path.IsPathRooted(relative) || firstSegment == "..")
            return path;

        return relative;
    }

    private static string? FindMatchingPattern(string normalizedPath, List<string> patterns, List<Regex> compiled)
    {
        for (int i = 0; i < patterns.Count; i++)
        {
            if (compiled[i].IsMatch(normalizedPath))
                return patterns[i];
        }

        var fileName = Path.GetFileName(normalizedPath);
        if (!string.IsNullOrEmpty(fileName) && fileName != normalizedPath)
        {
            for (int i = 0; i < patterns.Count; i++)
            {
                if (!patterns[i].Contains('/') && !patterns[i].Contains("**"))
                {
                    if (compiled[i].IsMatch(fileName))
                        return patterns[i];
                }
            }
        }

        return null;
    }

    public IEnumerable<string> ValidateLiteralPaths(string basePath)
    {
        var missing = new List<string>();
        foreach (var pattern in _patterns.Concat(_protectedPatterns))
        {
            if (!ContainsWildcard(pattern))
            {
                var fullPath = Path.Combine(basePath, pattern);
                if (!File.Exists(fullPath) && !Directory.Exists(fullPath))
                    missing.Add(pattern);
            }
        }
        return missing;
    }

    private string? GetOffLimitsPath(string basePath)
    {
        var projectRoot = _configService.GetProjectRoot(basePath);
        if (projectRoot == null)
            return null;

        var dydoRoot = _configService.GetDydoRoot(basePath);
        return Path.Combine(dydoRoot, OffLimitsFileName);
    }

    private static (List<string> patterns, List<string> whitelist, List<string> protectedPaths) ParseSections(string content)
    {
        var patterns = new List<string>();
        var whitelist = new List<string>();
        var protectedPaths = new List<string>();
        var lines = content.Split('\n');
        var inCodeBlock = false;
        var currentSection = "off-limits";

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();

            if (line.StartsWith("## ") || line.StartsWith("# "))
            {
                currentSection = ClassifySection(line, currentSection);
                continue;
            }

            if (line.StartsWith("```"))
            {
                inCodeBlock = !inCodeBlock;
                continue;
            }

            var candidate = ExtractPatternCandidate(line, inCodeBlock);
            if (candidate == null)
                continue;

            switch (currentSection)
            {
                case "whitelist": whitelist.Add(candidate); break;
                case "protected": protectedPaths.Add(candidate); break;
                default: patterns.Add(candidate); break;
            }
        }

        return (patterns, whitelist, protectedPaths);
    }

    private static string ClassifySection(string headerLine, string currentSection)
    {
        var lower = headerLine.ToLowerInvariant();
        if (lower.Contains("whitelist") || lower.Contains("exception"))
            return "whitelist";
        if (lower.Contains("protected"))
            return "protected";
        if (lower.Contains("off-limits") || lower.Contains("off limits"))
            return "off-limits";
        return currentSection;
    }

    private static string? ExtractPatternCandidate(string line, bool inCodeBlock)
    {
        string? candidate = null;

        if (inCodeBlock)
            candidate = line;
        else if (line.StartsWith("- ") || line.StartsWith("* "))
            candidate = line.TrimStart('-', '*', ' ');

        if (candidate == null)
            return null;

        if (string.IsNullOrWhiteSpace(candidate) || candidate.StartsWith('#'))
            return null;

        if (!inCodeBlock && !LooksLikePattern(candidate))
            return null;

        var commentIndex = candidate.IndexOf(" #", StringComparison.Ordinal);
        if (commentIndex > 0)
            candidate = candidate[..commentIndex].Trim();

        return string.IsNullOrWhiteSpace(candidate) ? null : candidate;
    }

    private static Regex CompileGlobToRegex(string pattern) => GlobMatcher.CompileGlob(pattern);

    private static bool ContainsWildcard(string pattern)
    {
        return pattern.Contains('*') || pattern.Contains('?');
    }

    private static bool LooksLikePattern(string text)
    {
        var spaceCount = text.Count(c => c == ' ');
        if (spaceCount >= 2)
            return false;

        return text.Contains('/') ||
               text.Contains('\\') ||
               text.Contains('*') ||
               text.Contains('?') ||
               text.StartsWith('.') ||
               (text.Contains('.') && !text.Contains(' '));
    }

    public IEnumerable<FormatValidationIssue> ValidateFormat(string? basePath = null)
    {
        var path = GetOffLimitsPath(basePath ?? _basePath ?? Environment.CurrentDirectory);
        if (path == null || !File.Exists(path))
            yield break;

        var content = File.ReadAllText(path);

        foreach (var issue in ValidateCodeBlocks(content))
            yield return issue;
        foreach (var issue in ValidatePatternPresence())
            yield return issue;
        foreach (var issue in ValidateDuplicates())
            yield return issue;
        foreach (var issue in ValidateWhitelistBreadth())
            yield return issue;
    }

    private static IEnumerable<FormatValidationIssue> ValidateCodeBlocks(string content)
    {
        var codeBlockCount = content.Split('\n').Count(l => l.Trim().StartsWith("```"));
        if (codeBlockCount % 2 != 0)
            yield return new FormatValidationIssue("Unclosed code block (``` without closing ```)", IsError: true);
    }

    private IEnumerable<FormatValidationIssue> ValidatePatternPresence()
    {
        if (_patterns.Count == 0 && _whitelistPatterns.Count == 0)
            yield return new FormatValidationIssue("No off-limits patterns defined", IsError: false);
    }

    private IEnumerable<FormatValidationIssue> ValidateDuplicates()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pattern in _patterns.Concat(_whitelistPatterns))
        {
            if (!seen.Add(pattern))
                yield return new FormatValidationIssue($"Duplicate pattern: {pattern}", IsError: false);
        }
    }

    private static readonly string[] BroadPatternLiterals = ["*", "**", "**/*"];

    private IEnumerable<FormatValidationIssue> ValidateWhitelistBreadth()
    {
        foreach (var pattern in _whitelistPatterns)
        {
            if (BroadPatternLiterals.Contains(pattern) || IsBroadWhitelistPattern(pattern))
                yield return new FormatValidationIssue($"Whitelist pattern '{pattern}' is too broad and may defeat security", IsError: false);
        }
    }

    private static bool IsBroadWhitelistPattern(string pattern)
    {
        if (!pattern.StartsWith("**/"))
            return false;

        var afterPrefix = pattern[3..];

        if (afterPrefix == ".*")
            return false;

        return afterPrefix.StartsWith('*') || afterPrefix.StartsWith('.');
    }
}
