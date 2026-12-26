namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>Which heredoc and here-string bodies are literal data, and the code pieces left when they are cut out.</summary>
public partial class BashCommandAnalyzer
{
    [GeneratedRegex(@"(?<!<)<<(?!<)")]
    private static partial Regex HeredocOperatorRegex();

    /// <summary>
    /// The commands a heredoc or here-string body may feed and stay literal data (DYD-406): each
    /// prints, filters or writes the text it is given and runs none of it. Any other program, under
    /// any path or quoting, runs or may run its stdin, so a body fed to it stays code, as before.
    /// </summary>
    private static readonly HashSet<string> DataCommands = new(StringComparer.OrdinalIgnoreCase)
        { "cat", "tee", "grep", "echo", "write-output", "set-content", "add-content", "out-file" };

    // Words that open or close a compound command, whose output a later line may pipe on.
    private static readonly HashSet<string> CompoundWords = new(StringComparer.OrdinalIgnoreCase)
        { "if", "then", "elif", "else", "fi", "for", "select", "while", "until", "do", "done", "case", "esac", "function", "coproc" };

    // Written into a body's command line where the body is, after ; && ||, and before ( ) { }; no
    // command line holds them.
    private const string BodyMark = "\u0004";
    private const string SequenceMark = "\u0005";
    private const string GroupMark = "\u0006";

    [GeneratedRegex(@";|&&|\|\|")]
    private static partial Regex SequenceRegex();

    [GeneratedRegex(@"[(){}]")]
    private static partial Regex GroupRegex();

    // What bash could read, outside quotes, as more than word text: a line break, a separator, a
    // group, a substitution, a redirection, a quote or a comment.
    [GeneratedRegex(@"[\r\n;&|()<>`$\\#""{}]")]
    private static partial Regex BashStructureRegex();

    /// <summary>One piece of a command's code, and the same piece with its expanding body kept.</summary>
    private sealed record CodePiece(string Code, string Expanding);

    // A literal-data body cut from text: the piece before it, and where the next piece starts.
    private sealed record DataBodyCut(CodePiece Piece, int Resume);

    /// <summary>
    /// The command cut at its literal-data bodies into the pieces a shell runs as code, each read on
    /// its own (DYD-406). A piece ends at a data body's opener line (a here-string leaves '' in its
    /// place and keeps the rest of its closing line); the next starts on the line after the
    /// terminator, in the original text, so no quote or comment of one piece reaches into another.
    /// A body is data only as <see cref="DataBody"/> says; the first that is not stays in its piece
    /// as code, and so does everything after it.
    /// </summary>
    private List<CodePiece> CodePieces(string command)
    {
        List<CodePiece> pieces = [];
        var start = 0;
        // Text with no body opener holds no body to cut, so it is not read (DYD-723). Keep the
        // original code when a child's extent is unsupported; cutting its enclosing data body would
        // discard executable text beyond an apparent substitution terminator.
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

    /// <summary>
    /// The first heredoc or here-string of <paramref name="text"/> from <paramref name="start"/>, a
    /// line start, cut out when it is literal data: its line is the first line of code, every
    /// command it feeds is a data command (<see cref="FeedsDataOnly"/>), and the text up to the line
    /// after it reads, so the piece after it starts as a shell left it. Otherwise null, failing closed.
    /// Each search and reading stays within the cut, so cutting every body costs the text's length
    /// once, not once per body (DYD-723). A heredoc the whole command's reading read to the same line
    /// reads there as it does alone: its line reads (<see cref="FeedsDataOnly"/>), only blank and
    /// comment lines come before it, and its body is the one that reading read, so it is not read again.
    /// </summary>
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

    // A heredoc is bash's: bash reads its opener line, and PowerShell too when it may run the command.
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

    // A here-string is PowerShell's: PowerShell reads its line, and bash too when it may run the
    // command, which then must read the here-string as words of that line (BashReadsAsWords).
    private DataBodyCut? HereStringData(string text, int start, Match hereString)
    {
        var lineStart = LineStart(text, hereString.Index);
        var end = hereString.Index + hereString.Length;
        // A closing marker attached to more word text is not a literal-data boundary.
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

        // A CRLF is one line break, so the piece ends before both halves: a carriage return left in it
        // would read as a bare one when the pieces are joined (DYD-641).
        var pieceEnd = lineEnd < text.Length && text[lineEnd - 1] == '\r' ? lineEnd - 1 : lineEnd;
        var code = text[start..hereString.Index] + "''" + text[end..pieceEnd];
        return new DataBodyCut(new CodePiece(code, hereString.Groups[1].Value == "\"" ? text[start..pieceEnd] : code), resume);
    }

    // pwsh 7.6.9 ends a here-string at the first line break, a bare carriage return among them, that a
    // quote of the opener's family and @ follow (DYD-641); HereStringRegex takes a line feed and the
    // opener's own quote only, so a body pwsh ends sooner holds code it runs.
    private static bool PwshEndsSooner(Match hereString) =>
        (hereString.Groups[1].Value == "'" ? PwshSingleTerminatorRegex() : PwshDoubleTerminatorRegex())
            .IsMatch(hereString.ValueSpan[..^2]);

    [GeneratedRegex(@"[\r\n]['\u2018\u2019\u201A\u201B]@")]
    private static partial Regex PwshSingleTerminatorRegex();

    [GeneratedRegex(@"[\r\n][""\u201C\u201D\u201E]@")]
    private static partial Regex PwshDoubleTerminatorRegex();

    // Only blank and comment lines come before the body's line, so no group, quote or pipe is open there.
    private static bool StartsItsPiece(string text, int start, int lineStart) => !CodeLines(text, start, lineStart).Any();

    // The lines of text from start to end that hold code, in order: neither blank nor a comment. A
    // bare carriage return ends a line, as pwsh 7.6.9 ends a comment at one (DYD-641); to bash, which
    // reads it as word text, the split can only add code, and a line a pipe starts goes on only in
    // pwsh. Each line is cut only when it is asked for.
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

    /// <summary>
    /// Whether a body, at the mark in its command <paramref name="line"/>, feeds only data commands
    /// in every reading of that line: the line reads for certain as simple commands joined by
    /// <c>;</c>, <c>&amp;&amp;</c>, <c>||</c> and pipes, with no group, substitution or compound
    /// command; the command reading the body is a data command named as such (a here-string may
    /// also stand alone), and so is each command its output is piped on to. The line does not go
    /// on past its break: no trailing \ or `, and no next line of code, in text from after, starting with a pipe.
    /// </summary>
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

    // A command with no group mark, not part of a compound command.
    private static bool IsSimple(List<string> words) =>
        !words.Contains(GroupMark) && !(Unmarked(words) is [var first, ..] && CompoundWords.Contains(first));

    // The command reading the body: a data command, or for a here-string the here-string alone.
    private static bool ReadsBody(List<string> words, bool hereString) =>
        (hereString && words is [BodyMark]) || (words is [var program, ..] && program != BodyMark && DataCommands.Contains(program));

    private static List<string> Unmarked(List<string> words) =>
        words is [PipeMark or SequenceMark, .. var rest] ? rest : words;

    /// <summary>
    /// Whether bash reads a here-string as words of the command it stands in: @'...'@ is @ and
    /// single-quoted text, and each stretch an even number of ' in the body leaves outside quotes
    /// holds only word text (<see cref="BashStructureRegex"/>); @"..."@ holds no " or \.
    /// </summary>
    private static bool BashReadsAsWords(string hereString)
    {
        var inner = hereString[2..^2];
        if (hereString[1] == '"')
            return !inner.Contains('"') && !inner.Contains('\\');
        var stretches = inner.Split('\'');
        return stretches.Length % 2 == 1 && stretches.Where((_, i) => i % 2 == 1).All(stretch => !BashStructureRegex().IsMatch(stretch));
    }

    // A body's line starts after a line feed only: each reading of the line takes a bare carriage
    // return as its shell does, and bash's must see a comment before one hide the opener (DYD-641).
    private static int LineStart(string text, int index) => index == 0 ? 0 : text.LastIndexOf('\n', index - 1) + 1;
}
