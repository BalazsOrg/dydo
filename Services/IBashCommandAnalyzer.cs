namespace DynaDocs.Services;

public interface IBashCommandAnalyzer
{
    BashAnalysisResult Analyze(string command);

    (bool IsDangerous, string? Reason) CheckDangerousPatterns(string command);

    /// <summary>
    /// Detect needless cd+command compounds (e.g. "cd /path && git diff", "cd /path && grep ...").
    /// </summary>
    (bool IsMatch, string? CdPath, string? RestCommand) DetectNeedlessCd(string command);
}
