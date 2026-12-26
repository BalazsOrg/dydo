namespace DynaDocs.Services;

using System.Text.RegularExpressions;

/// <summary>Which text of a command is data to the nudges.</summary>
public partial class BashCommandAnalyzer
{
    /// <summary>
    /// Whether a raw nudge match counts. Every unquoted or unknown quoted operand counts;
    /// only the recorded quoted search/filter roles, comments and data bodies are exempt.
    /// Known executable strings are read recursively, preserving code inside quoted arguments.
    /// </summary>
    // A command's data positions are classified once, then every raw nudge match is a lookup.
    // Positions retain their source coordinates through words, body normalization and command strings.
    internal static Func<int, bool> NudgeClassifier(string text, ShellDialect dialect)
    {
        var data = new NudgeDataReading().Read(text, dialect, BodyOutput.Data, 0);
        return index => index < 0 || index >= data.Length || !data[index];
    }

    private sealed class NudgeDataReading
    {
        private readonly Dictionary<ShellReader.Command, BodyOutput> _outputs = [];
        private readonly Dictionary<ShellReader.Scope, bool> _compound = [];
        private readonly Dictionary<ShellReader.Body, bool> _bodySurface = [];
        private readonly Dictionary<ShellReader.Command, ShellDialect?> _stdin = [];
        private readonly Dictionary<string, HashSet<Range>> _filters = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<(string Text, ShellDialect Dialect, BodyOutput Output, int Depth), bool[]> _read = [];

        public bool[] Read(string text, ShellDialect dialect, BodyOutput output, int depth)
        {
            var key = (text, dialect, output, depth);
            if (!_read.TryGetValue(key, out var data))
            {
                data = ReadData(text, dialect, output, depth);
                _read.Add(key, data);
            }
            return data;
        }

        private bool[] ReadData(string text, ShellDialect dialect, BodyOutput output, int depth)
        {
            var data = new bool[text.Length + 1];
            if (depth > MaxCommandLineDepth || HasLaunchMark(text))
                return data;
            bool[] readings = dialect switch
            {
                ShellDialect.Posix => [true],
                ShellDialect.PowerShell => [false],
                _ => [true, false],
            };
            var first = true;
            foreach (var posix in readings)
            {
                var reading = ShellReader.Read(text, posix);
                if (reading.Failed)
                    return new bool[text.Length + 1];
                var current = ScopeData(reading.Source, output, depth);
                for (var i = 0; i < data.Length; i++)
                    data[i] = first ? current[i] : data[i] && current[i];
                first = false;
            }
            return data;
        }

        private bool[] ScopeData(ShellReader.Scope source, BodyOutput output, int depth)
        {
            var data = new bool[source.End - source.Start + 1];
            foreach (var comment in source.Comments)
                Fill(data, source.Start, comment.Start.Value + 1, comment.End.Value + 1, true);
            foreach (var command in source.Commands)
            {
                Words(command, data, output, depth);
                foreach (var body in command.Bodies)
                    Body(body, data, output, depth);
            }
            foreach (var child in source.Children)
            {
                var inner = ScopeData(child, output, depth);
                if (child.DerivedBody is { } body)
                    Project(inner, child.Start, body.Origins, source, data);
                else
                    for (var i = 0; i < inner.Length; i++)
                        if (inner[i]) data[child.Start - source.Start + i] = true;
            }
            Executions(source, data, output, depth);
            return data;
        }

        private void Executions(ShellReader.Scope source, bool[] data, BodyOutput output, int depth)
        {
            foreach (var edge in source.Executions)
            {
                if (edge.Kind == ShellReader.ExecutionKind.Group && edge.Child is { } group)
                    CountGroupWords(group, data, source.Start);
                if (edge.Capture is not { } capture || !CompletedExecution(edge))
                    continue;
                var inner = Read(capture.Text, ShellDialect.Posix, CaptureOutput(edge, output), depth + 1);
                Project(inner, 0, capture.Origins, source, data);
            }
        }

        // GroupWord emits child words into an unquoted parent word too. That representation
        // still counts; a child's quoted-data role cannot discharge its parent's occurrence.
        private static void CountGroupWords(ShellReader.Scope group, bool[] data, int start)
        {
            foreach (var range in GroupWordRanges(group))
                Fill(data, start, range.Start.Value, range.End.Value, false);
        }

        // Source ranges include comments and delimiters that GroupWord never emits. Follow only
        // emitted characters, projecting normalized body coordinates back to their source.
        private static IEnumerable<Range> GroupWordRanges(ShellReader.Scope group)
        {
            foreach (var origins in group.Commands.SelectMany(command => command.WordOrigins))
                foreach (var run in origins.SourceRanges())
                    if (ReferenceEquals(run.Source.Text, group.Text)) yield return run.Range;
            foreach (var child in group.Children)
                foreach (var range in GroupWordRanges(child))
                {
                    if (child.DerivedBody is not { } body)
                        yield return range;
                    else
                        foreach (var run in body.Origins.SourceRanges(range.Start.Value, range.End.Value))
                            yield return run.Range;
                }
        }

        private void Words(ShellReader.Command command, bool[] data, BodyOutput output, int depth)
        {
            var source = command.Source;
            var literalPrefix = true;
            for (var i = 0; i < command.Words.Count; i++)
            {
                var range = command.WordRanges[i];
                var raw = command.RawWord(i);
                if (LiteralNudgeQuoteRegex().IsMatch(raw)
                    && ((literalPrefix && QuotedSearchPattern(command, i, raw[0]))
                        || (!source.Posix && FilterWords(source.Text).Contains(range))))
                    Fill(data, source.Start, range.Start.Value + 1, range.End.Value, true);
                literalPrefix &= raw == command.Words[i];
            }
            Script(command, data, output, depth);
        }

        private HashSet<Range> FilterWords(string text)
        {
            if (!_filters.TryGetValue(text, out var words))
            {
                words = [.. ProcessFilterOperandPattern.Matches(text).Select(match => match.Groups["operand"])
                    .Select(group => group.Index..(group.Index + group.Length))];
                _filters.Add(text, words);
            }
            return words;
        }

        private void Script(ShellReader.Command command, bool[] data, BodyOutput output, int depth)
        {
            if (ProgramCall(command.Words) is not { } call
                || CommandPosition.ScriptOf(call.Program, call.Arguments) is not { Encoded: false } script)
                return;
            var inner = Read(script.Text, script.Dialect, Output(command, output), depth + 1);
            var exact = command.Words.FindIndex(word => ReferenceEquals(word, script.Text));
            if (exact >= 0)
            {
                ProjectScriptWord(command, exact, inner, 0, data);
                return;
            }
            var end = script.Text.Length;
            for (var word = command.Words.Count - 1; word >= 0 && end > 0; word--)
            {
                var text = command.Words[word];
                if (text.Length > end || !script.Text.AsSpan(0, end).EndsWith(text, StringComparison.Ordinal))
                    break;
                end -= text.Length;
                ProjectScriptWord(command, word, inner, end, data);
                if (end > 0 && script.Text[end - 1] == ' ') end--;
            }
        }

        private static void ProjectScriptWord(ShellReader.Command command, int word, bool[] inner, int start, bool[] data)
        {
            if (!ScriptWordIsQuoted(command, word))
                return;
            for (var i = 0; i < command.Words[word].Length; i++)
                if (inner[start + i] && command.WordOrigins[word].At(i) is { } origin
                    && ReferenceEquals(origin.Source, command.Source))
                    data[origin.Offset - command.Source.Start] = true;
        }

        private void Body(ShellReader.Body body, bool[] data, BodyOutput output, int depth)
        {
            if (!Surface(body))
                return;
            var owner = body.Owner;
            if (body.Kind != ShellReader.BodyKind.HereString && StdinOf(owner) is { } dialect)
                Project(Read(body.Text, dialect, Output(owner, output), depth + 1), 0, body.Origins, owner.Source, data);
            else if (BodyIsData(body) && Output(owner, output) == BodyOutput.Data)
                LiteralBody(body, data);
            foreach (var edge in body.Expansions)
                if (RawToken(edge) is { } token)
                    Fill(data, owner.Source.Start, token.Start.Value + 1, token.End.Value, false);
        }

        private static void LiteralBody(ShellReader.Body body, bool[] data)
        {
            var source = body.Owner.Source;
            var single = source.Posix && body.Kind == ShellReader.BodyKind.HereString
                && source.Text[body.Whole.Start.Value + 1] == '\'';
            var quoted = true;
            for (var at = body.Content.Start.Value; at < body.Content.End.Value; at++)
            {
                if (quoted) data[at - source.Start] = true;
                if (single && source.Text[at] == '\'') quoted = !quoted;
            }
        }

        private bool Surface(ShellReader.Body body)
        {
            if (!_bodySurface.TryGetValue(body, out var valid))
            {
                valid = BodyPositionIsData(body, body.Content.Start.Value);
                _bodySurface.Add(body, valid);
            }
            return valid;
        }

        private BodyOutput CaptureOutput(ShellReader.Host host, BodyOutput output)
        {
            if (RawToken(host) == null || !Surface(host.Body!))
                return BodyOutput.Unknown;
            if (StdinOf(host.Command) != null)
                return BodyOutput.Executable;
            return BodyIsData(host.Body!) ? Output(host.Command, output) : BodyOutput.Unknown;
        }

        private ShellDialect? StdinOf(ShellReader.Command command)
        {
            if (!_stdin.TryGetValue(command, out var dialect))
            {
                dialect = ProgramCall(command.Words) is { } call ? StdinShellDialect(call.Program, call.Arguments) : null;
                _stdin.Add(command, dialect);
            }
            return dialect;
        }

        private BodyOutput Output(ShellReader.Command command, BodyOutput inherited)
        {
            if (_outputs.TryGetValue(command, out var known)) return known;
            if (!_compound.TryGetValue(command.Source, out var compound))
            {
                compound = command.Source.Commands.Any(c => c.Words.Count > 0 && CompoundWords.Contains(c.Words[0]));
                _compound.Add(command.Source, compound);
            }
            var chain = new List<ShellReader.Command>();
            var current = command;
            while (!_outputs.TryGetValue(current, out known))
            {
                chain.Add(current);
                if (compound || current.UncertainFeed || current.HeaderExpansion
                    || current.RedirectTargets.Any(r => !LiteralRedirect(current.Source, r)))
                { known = BodyOutput.Unknown; break; }
                if (!current.PipesOutput)
                {
                    known = current.Source.Host is { } host ? CaptureOutput(host, inherited) : inherited;
                    break;
                }
                if (current.Next is not { } next) { known = BodyOutput.Unknown; break; }
                if (next.Words is [var first, ..] && DataCommands.Contains(first)) { current = next; continue; }
                known = ConsumerOutput(next);
                break;
            }
            foreach (var item in chain) _outputs[item] = known;
            return known;
        }

        private static BodyOutput ConsumerOutput(ShellReader.Command command) =>
            ProgramCall(command.Words) is { } call
            && (StdinShellDialect(call.Program, call.Arguments) != null || call.Program is "iex" or "invoke-expression")
                ? BodyOutput.Executable : BodyOutput.Unknown;

        private static void Project(bool[] inner, int start, ShellReader.TextOrigins origins, ShellReader.Scope source, bool[] data)
        {
            for (var i = 0; i < inner.Length; i++)
                if (inner[i] && origins.At(start + i) is { } origin && ReferenceEquals(origin.Source, source))
                    data[origin.Offset - source.Start] = true;
        }

        private static void Fill(bool[] data, int start, int from, int to, bool value)
        {
            Array.Fill(data, value, from - start, to - from);
        }
    }

    private enum BodyOutput { Data, Executable, Unknown }
    private static bool HasLaunchMark(string text) => text.Contains(LaunchMark, StringComparison.Ordinal);
}
