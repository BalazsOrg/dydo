namespace DynaDocs.Serialization;

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

internal static class JsonText
{
    private const char Bom = '﻿';

    private static readonly Encoding Utf8 = new UTF8Encoding(false);

    public static byte[] Encode(StoredText? original, string text)
    {
        var encoding = original?.Encoding ?? Utf8;
        if (encoding is not UTF8Encoding && !text.StartsWith(Bom))
            text = Bom + text;
        return encoding.GetBytes(text);
    }

    public static JsonNode? Parse(string text) => JsonNode.Parse(text.TrimStart(Bom));

    public static string Render(string? original, JsonNode target)
    {
        if (string.IsNullOrWhiteSpace(original?.TrimStart(Bom)))
            return Fresh(target, "", new Style("\n", ' ', 2)) + "\n";

        var bom = original.StartsWith(Bom) ? Bom.ToString() : "";
        var source = new Source(Encoding.UTF8.GetBytes(original[bom.Length..]));
        var root = source.ReadRoot();
        return bom + source.Slice(0, root.Start) + new Renderer(source).Render(root, target)
            + source.Slice(root.End, source.Bytes.Length);
    }

    public static JsonNode? Merge(JsonNode? original, JsonNode? baseline, JsonNode? updated)
    {
        if (JsonNode.DeepEquals(baseline, updated))
            return original;

        switch (original, baseline, updated)
        {
            case (JsonObject o, JsonObject b, JsonObject u):
                foreach (var (key, value) in u.ToList())
                {
                    var current = o[key];
                    var merged = Merge(current, b[key], value);
                    if (!ReferenceEquals(merged, current))
                        o[key] = merged;
                }
                foreach (var key in b.Select(member => member.Key).Where(key => !u.ContainsKey(key)).ToList())
                    o.Remove(key);
                return o;

            case (JsonArray o, JsonArray b, JsonArray u) when o.Count == b.Count:
                for (var i = 0; i < u.Count; i++)
                {
                    if (i >= o.Count)
                    {
                        o.Add(u[i]?.DeepClone());
                        continue;
                    }
                    var merged = Merge(o[i], b[i], u[i]);
                    if (!ReferenceEquals(merged, o[i]))
                        o[i] = merged;
                }
                while (o.Count > u.Count)
                    o.RemoveAt(o.Count - 1);
                return o;

            default:
                return updated?.DeepClone();
        }
    }

    private static string Fresh(JsonNode? node, string indent, Style style)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions
               {
                   Indented = true,
                   IndentCharacter = style.IndentCharacter,
                   IndentSize = style.IndentSize,
                   NewLine = "\n",
                   Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
               }))
        {
            if (node == null)
                writer.WriteNullValue();
            else
                node.WriteTo(writer);
        }
        return Encoding.UTF8.GetString(stream.ToArray()).Replace("\n", style.NewLine + indent);
    }

    private sealed record Style(string NewLine, char IndentCharacter, int IndentSize)
    {
        public string Unit => new(IndentCharacter, IndentSize);
    }

    private sealed record Part(string? Name, string Lead, int KeyStart, Span Value);

    private sealed record Span(JsonTokenType Kind, int Start, int End, List<Part> Parts, int TrailStart);

    private sealed class Source(byte[] bytes)
    {
        public byte[] Bytes { get; } = bytes;

        public string Slice(int start, int end) => Encoding.UTF8.GetString(Bytes, start, end - start);

        public Span ReadRoot()
        {
            var reader = new Utf8JsonReader(Bytes);
            if (!reader.Read())
                throw new JsonException("empty document");
            var root = ReadValue(ref reader);
            reader.Read();
            return root;
        }

        private Span ReadValue(ref Utf8JsonReader reader)
        {
            var start = (int)reader.TokenStartIndex;
            var kind = reader.TokenType;
            if (kind is not (JsonTokenType.StartObject or JsonTokenType.StartArray))
                return new Span(kind, start, (int)reader.BytesConsumed, [], 0);

            var parts = new List<Part>();
            var after = (int)reader.BytesConsumed;
            while (reader.Read() && reader.TokenType is not (JsonTokenType.EndObject or JsonTokenType.EndArray))
            {
                var keyStart = (int)reader.TokenStartIndex;
                string? name = null;
                if (reader.TokenType == JsonTokenType.PropertyName)
                {
                    name = reader.GetString();
                    reader.Read();
                }
                var gap = Slice(after, keyStart);
                var value = ReadValue(ref reader);
                parts.Add(new Part(name, gap[(gap.IndexOf(',') + 1)..], keyStart, value));
                after = value.End;
            }
            return new Span(kind, start, (int)reader.BytesConsumed, parts, after);
        }
    }

    private sealed class Renderer(Source source)
    {
        private readonly Style _style = Infer(source.Slice(0, source.Bytes.Length));

        public string Render(Span span, JsonNode? target)
        {
            if (JsonNode.DeepEquals(Node(span), target))
                return source.Slice(span.Start, span.End);
            return (span.Kind, target) switch
            {
                (JsonTokenType.StartObject, JsonObject members) => RenderObject(span, members),
                (JsonTokenType.StartArray, JsonArray items) => RenderArray(span, items),
                _ => Fresh(target, LineIndent(span.Start), _style)
            };
        }

        private string RenderObject(Span span, JsonObject target)
        {
            var parts = target.Select(member =>
            {
                var part = span.Parts.FirstOrDefault(candidate => candidate.Name == member.Key);
                if (part != null)
                    return part.Lead + source.Slice(part.KeyStart, part.Value.Start) + Render(part.Value, member.Value);
                var lead = NewLead(span);
                return lead + Fresh(JsonValue.Create(member.Key), "", _style) + ": "
                    + Fresh(member.Value, Indent(lead), _style);
            });
            return Container(span, target.Count, parts, '{', '}');
        }

        private string RenderArray(Span span, JsonArray target)
        {
            var originals = span.Parts.Select(part => Node(part.Value)).ToList();
            var matched = Match(originals, target);
            var parts = target.Select((item, i) =>
            {
                if (matched[i] >= 0)
                {
                    var part = span.Parts[matched[i]];
                    return part.Lead + Render(part.Value, item);
                }
                var lead = NewLead(span);
                return lead + Fresh(item, Indent(lead), _style);
            });
            return Container(span, target.Count, parts, '[', ']');
        }

        private string Container(Span span, int count, IEnumerable<string> parts, char open, char close)
        {
            if (count == 0)
                return $"{open}{close}";
            var trail = span.Parts.Count > 0
                ? source.Slice(span.TrailStart, span.End - 1)
                : _style.NewLine + LineIndent(span.Start);
            return open + string.Join(",", parts) + trail + close;
        }

        private static int[] Match(List<JsonNode?> originals, JsonArray target)
        {
            var matched = Enumerable.Repeat(-1, target.Count).ToArray();
            var next = 0;
            for (var i = 0; i < target.Count; i++)
            {
                var at = originals.FindIndex(next, original => JsonNode.DeepEquals(original, target[i]));
                if (at < 0)
                    continue;
                matched[i] = at;
                next = at + 1;
            }

            while (Reuse(originals, target, matched) is { } reuse)
                matched[reuse.Item] = reuse.Original;
            return matched;
        }

        private static (int Item, int Original)? Reuse(List<JsonNode?> originals, JsonArray target, int[] matched)
        {
            var pairs =
                from i in Enumerable.Range(0, target.Count)
                where matched[i] < 0
                let low = matched.Take(i).Where(at => at >= 0).DefaultIfEmpty(-1).Max() + 1
                let high = matched.Skip(i + 1).Where(at => at >= 0).DefaultIfEmpty(originals.Count).First()
                from at in Enumerable.Range(low, high - low)
                where originals[at]?.GetValueKind() == target[i]?.GetValueKind()
                select ((int Item, int Original)?)(i, at);
            return pairs.Reverse().MaxBy(pair => SharedMembers(originals[pair!.Value.Original], target[pair.Value.Item]));
        }

        private static int SharedMembers(JsonNode? original, JsonNode? item) =>
            original is JsonObject members && item is JsonObject itemMembers
                ? itemMembers.Count(member => members.TryGetPropertyValue(member.Key, out var value)
                    && JsonNode.DeepEquals(value, member.Value))
                : 0;

        private string NewLead(Span container) => container.Parts.Count > 0
            ? container.Parts[^1].Lead
            : _style.NewLine + LineIndent(container.Start) + _style.Unit;

        private JsonNode? Node(Span span) => JsonNode.Parse(source.Slice(span.Start, span.End));

        private static string Indent(string lead) => lead[(lead.LastIndexOf('\n') + 1)..];

        private string LineIndent(int position)
        {
            var lineStart = Array.LastIndexOf(source.Bytes, (byte)'\n', Math.Max(position - 1, 0)) + 1;
            var end = lineStart;
            while (end < position && source.Bytes[end] is (byte)' ' or (byte)'\t')
                end++;
            return source.Slice(lineStart, end);
        }

        private static Style Infer(string text)
        {
            var newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
            var line = text.Split('\n').Skip(1).FirstOrDefault(candidate => candidate.Length > 0 && candidate[0] is ' ' or '\t');
            if (line == null)
                return new Style(newline, ' ', 2);
            var indent = line.Length - line.TrimStart(' ', '\t').Length;
            return new Style(newline, line[0], line[0] == '\t' ? 1 : indent);
        }
    }
}
