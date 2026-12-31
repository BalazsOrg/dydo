namespace DynaDocs.Utils;

using DynaDocs.Models;

public static class ConsoleOutput
{
    public static void WriteError(string text)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.Error.WriteLine(text);
        Console.ResetColor();
    }

    public static void WriteWarning(string text)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine(text);
        Console.ResetColor();
    }

    public static void WriteSuccess(string text)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine(text);
        Console.ResetColor();
    }

    public static void WriteViolations(ValidationResult result, int projectErrors = 0)
    {
        var errors = result.Violations.Where(v => v.Severity == ViolationSeverity.Error).ToList();
        var warnings = result.Violations.Where(v => v.Severity == ViolationSeverity.Warning).ToList();

        if (errors.Count > 0)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("ERRORS:");
            Console.ResetColor();
            foreach (var fileGroup in errors.GroupBy(v => v.FilePath).OrderBy(g => g.Key))
            {
                Console.WriteLine($"  {fileGroup.Key}");
                foreach (var violation in fileGroup)
                {
                    var lineInfo = violation.LineNumber.HasValue ? $"Line {violation.LineNumber}: " : "";
                    Console.WriteLine($"    - {lineInfo}{violation.Message}");
                }
            }
            Console.WriteLine();
        }

        if (warnings.Count > 0)
        {
            WriteWarning("WARNINGS:");
            foreach (var fileGroup in warnings.GroupBy(v => v.FilePath).OrderBy(g => g.Key))
            {
                Console.WriteLine($"  {fileGroup.Key}");
                foreach (var violation in fileGroup)
                {
                    var lineInfo = violation.LineNumber.HasValue ? $"Line {violation.LineNumber}: " : "";
                    Console.WriteLine($"    - {lineInfo}{violation.Message}");
                }
            }
            Console.WriteLine();
        }

        var scope = projectErrors == 0
            ? $"in {result.TotalFilesChecked} files"
            : $"across project checks and {result.TotalFilesChecked} files";
        Console.WriteLine($"Found {result.ErrorCount + projectErrors} errors, {result.WarningCount} warnings {scope}.");
    }
}
