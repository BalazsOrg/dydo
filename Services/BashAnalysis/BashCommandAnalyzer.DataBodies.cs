namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>Which heredoc and here-string bodies are literal data, and the code pieces left when they are cut out.</summary>
public partial class BashCommandAnalyzer
{
    [GeneratedRegex(@"(?<!<)<<(?!<)")]
    private static partial Regex HeredocOperatorRegex();

    private static readonly HashSet<string> DataCommands = new(StringComparer.OrdinalIgnoreCase)
        { "cat", "tee", "grep", "echo", "write-output", "set-content", "add-content", "out-file" };

    private static readonly HashSet<string> CompoundWords = new(StringComparer.OrdinalIgnoreCase)
        { "if", "then", "elif", "else", "fi", "for", "select", "while", "until", "do", "done", "case", "esac", "function", "coproc" };

    private const string BodyMark = "\u0004";
    private const string SequenceMark = "\u0005";
    private const string GroupMark = "\u0006";

    [GeneratedRegex(@";|&&|\|\|")]
    private static partial Regex SequenceRegex();

    [GeneratedRegex(@"[(){}]")]
    private static partial Regex GroupRegex();

    [GeneratedRegex(@"[\r\n;&|()<>`$\\#""{}]")]
    private static partial Regex BashStructureRegex();

    private sealed record CodePiece(string Code, string Expanding);

    private sealed record DataBodyCut(CodePiece Piece, int Resume);

    private List<CodePiece> CodePieces(string command)
    {
        List<CodePiece> pieces = [];
        var start = 0;
        if (HasBodyOpener(command) && ShellReader.Read(command, _shell != ShellDialect.PowerShell) is { Failed: false } reading)
        {
            var openers = ClosedOpeners(command, reading);
            while (DataBody(command, start, openers) is { } cut)
            {
                pieces.Add(cut.Piece);
                start = cut.Resume;
            }
        }

        var rest = command[start..];
        pieces.Add(new CodePiece(rest, rest));
        return pieces;
    }

    private static bool HasBodyOpener(string text) => text.Contains("<<", StringComparison.Ordinal)
        || text.Contains("@'", StringComparison.Ordinal) || text.Contains("@\"", StringComparison.Ordinal);

    private DataBodyCut? DataBody(string text, int start, ClosedBodyOpeners openers)
    {
        var heredocAt = FirstOpener(openers.Heredocs, start);
        var hereStringAt = FirstOpener(openers.HereStrings, start);
        DataBodyCut? cut = null;
        var read = false;
        if (hereStringAt < heredocAt)
            cut = HereStringData(text, start, HereStringRegex().Match(text, hereStringAt));
        else if (heredocAt != int.MaxValue)
        {
            var heredoc = HeredocBodyRegex().Match(text, heredocAt);
            cut = HeredocData(text, start, heredoc);
            read = openers.ReadHeredocs.Contains((heredoc.Index, heredoc.Index + heredoc.Length));
        }
        return cut != null && (read || !ShellReader.Read(text[start..cut.Resume], _shell != ShellDialect.PowerShell).Failed) ? cut : null;
    }

    private DataBodyCut? HeredocData(string text, int start, Match heredoc)
    {
        var lineStart = LineStart(text, heredoc.Index);
        var openerEnd = heredoc.Index + heredoc.Groups[1].Value.TrimEnd().Length;
        var end = heredoc.Index + heredoc.Length;
        var line = text[lineStart..heredoc.Index] + $" {BodyMark} " + text[heredoc.Index..openerEnd];
        bool[] readings = _shell == ShellDialect.Posix ? [true] : [true, false];
        if (!StartsItsPiece(text, start, lineStart) || HeredocOperatorRegex().Count(line) != 1
            || !FeedsDataOnly(line, readings, hereString: false, text, end))
            return null;

        var code = text[start..openerEnd];
        return new DataBodyCut(new CodePiece(code, heredoc.Groups[3].Length == 0 ? text[start..end] : code), end);
    }

    private DataBodyCut? HereStringData(string text, int start, Match hereString)
    {
        var lineStart = LineStart(text, hereString.Index);
        var end = hereString.Index + hereString.Length;
        if (end < text.Length && !char.IsWhiteSpace(text[end]) && text[end] is not (';' or '|' or '&' or '<' or '>'))
            return null;
        var lineEnd = text.IndexOf('\n', end) is var at and >= 0 ? at : text.Length;
        var resume = Math.Min(lineEnd + 1, text.Length);
        var line = text[lineStart..hereString.Index] + $" {BodyMark} " + text[end..lineEnd];
        var powerShell = _shell == ShellDialect.PowerShell;
        bool[] readings = powerShell ? [false] : [false, true];
        if (PwshEndsSooner(hereString) || !StartsItsPiece(text, start, lineStart) || HeredocOperatorRegex().IsMatch(line)
            || (!powerShell && !BashReadsAsWords(hereString.Value))
            || !FeedsDataOnly(line, readings, hereString: true, text, resume))
            return null;

        var pieceEnd = lineEnd < text.Length && text[lineEnd - 1] == '\r' ? lineEnd - 1 : lineEnd;
        var code = text[start..hereString.Index] + "''" + text[end..pieceEnd];
        return new DataBodyCut(new CodePiece(code, hereString.Groups[1].Value == "\"" ? text[start..pieceEnd] : code), resume);
    }

    // QUIRK(PowerShell 7.6.9): a bare carriage return counts as a line break, so a closing mark right after one ends a here-string, and what follows is code.
    private static bool PwshEndsSooner(Match hereString) =>
        (hereString.Groups[1].Value == "'" ? PwshSingleTerminatorRegex() : PwshDoubleTerminatorRegex())
            .IsMatch(hereString.ValueSpan[..^2]);

    [GeneratedRegex(@"[\r\n]['\u2018\u2019\u201A\u201B]@")]
    private static partial Regex PwshSingleTerminatorRegex();

    [GeneratedRegex(@"[\r\n][""\u201C\u201D\u201E]@")]
    private static partial Regex PwshDoubleTerminatorRegex();

    private static bool StartsItsPiece(string text, int start, int lineStart) => !CodeLines(text, start, lineStart).Any();

    private static IEnumerable<string> CodeLines(string text, int start, int end)
    {
        while (start < end)
        {
            var lineEnd = text.AsSpan(start, end - start).IndexOfAny('\n', '\r') is var at and >= 0 ? start + at : end;
            if (text[start..lineEnd].Trim() is [not '#', ..] line)
                yield return line;
            start = lineEnd + 1;
        }
    }

    private static bool FeedsDataOnly(string line, bool[] readings, bool hereString, string text, int after)
    {
        if (line.TrimEnd() is [.., '\\' or '`'] || CodeLines(text, after, text.Length).FirstOrDefault() is ['|', ..])
            return false;

        var marked = PipeRegex().Replace(
            SequenceRegex().Replace(GroupRegex().Replace(line, $" {GroupMark} $0"), $"$0{SequenceMark} "),
            pipe => pipe.Value + PipeMark + " ");
        return readings.All(posix => ReadsAsDataOnly(ShellReader.Read(marked, posix), hereString));
    }

    private static bool ReadsAsDataOnly(ShellReader.Reading reading, bool hereString)
    {
        var commands = reading.Commands.Select(command => command.Words).ToList();
        var body = commands.FindIndex(words => words.Contains(BodyMark));
        return !reading.Failed && reading.Substitutions.Count == 0 && body >= 0
            && commands.All(IsSimple) && commands.Skip(1).All(words => words is [PipeMark or SequenceMark, ..])
            && commands.Count(words => words.Any(word => word.Contains(BodyMark, StringComparison.Ordinal))) == 1
            && ReadsBody(Unmarked(commands[body]), hereString)
            && commands.Skip(body + 1).TakeWhile(words => words is not [SequenceMark, ..])
                .All(words => Unmarked(words) is [var program, ..] && DataCommands.Contains(program));
    }

    private static bool IsSimple(List<string> words) =>
        !words.Contains(GroupMark) && !(Unmarked(words) is [var first, ..] && CompoundWords.Contains(first));

    private static bool ReadsBody(List<string> words, bool hereString) =>
        (hereString && words is [BodyMark]) || (words is [var program, ..] && program != BodyMark && DataCommands.Contains(program));

    private static List<string> Unmarked(List<string> words) =>
        words is [PipeMark or SequenceMark, .. var rest] ? rest : words;

    private static bool BashReadsAsWords(string hereString)
    {
        var inner = hereString[2..^2];
        if (hereString[1] == '"')
            return !inner.Contains('"') && !inner.Contains('\\');
        var stretches = inner.Split('\'');
        return stretches.Length % 2 == 1 && stretches.Where((_, i) => i % 2 == 1).All(stretch => !BashStructureRegex().IsMatch(stretch));
    }

    private static int LineStart(string text, int index) => index == 0 ? 0 : text.LastIndexOf('\n', index - 1) + 1;
}
