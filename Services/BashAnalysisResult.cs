namespace DynaDocs.Services;

public class BashAnalysisResult
{
    public List<FileOperation> Operations { get; } = [];
    public bool HasDangerousPattern { get; set; }
    public string? DangerousPatternReason { get; set; }
    public List<string> Warnings { get; } = [];
    /// <summary>
    /// True when command substitution, variable expansion, or other bypass techniques
    /// make the file operation analysis unreliable.
    /// </summary>
    public bool HasBypassAttempt { get; set; }
    internal bool HasCommandLineBreak { get; set; }
}
