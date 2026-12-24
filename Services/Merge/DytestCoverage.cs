namespace DynaDocs.Services.Merge;

using System.IO.Enumeration;
using System.Text.Json;
using System.Text.Json.Nodes;
using static GitHubJson;

/// <summary>
/// Which source files a commit's <c>dytest.profile.json</c> has DYTEST cover, read as DYTEST 0.2.0 reads it: the
/// <c>gate.sources</c> patterns, whose <c>*</c> crosses folders, over the file types it measures.
/// </summary>
internal sealed class DytestCoverage
{
    public const string ProfileName = "dytest.profile.json";

    // The types DYTEST's producers measure. A listed file of another type can never get a green.
    private static readonly HashSet<string> Measured =
        new([".py", ".cs", ".ts", ".tsx", ".mts", ".cts", ".js", ".jsx", ".mjs", ".cjs"], StringComparer.Ordinal);

    private readonly Dictionary<string, string?> _parents = [];
    private readonly List<(string Pattern, IReadOnlyList<string> Owners)> _sources = [];

    private DytestCoverage(string? nothing) => Nothing = nothing;

    /// <summary>Why the profile covers no file at all; null when it lists some.</summary>
    public string? Nothing { get; }

    /// <param name="text">The profile's text; null when there is none.</param>
    /// <exception cref="InvalidDataException">The profile cannot be read, so what it covers is unknown.</exception>
    public static DytestCoverage Read(string? text)
    {
        if (text == null)
            return new DytestCoverage($"this project has no {ProfileName}");
        var profile = Parse(text);
        if (At(profile, "gate") is not JsonObject gate)
            return new DytestCoverage($"{ProfileName} has no gate");
        if (!Flag(gate, "enabled"))
            return new DytestCoverage($"the gate in {ProfileName} is turned off");
        var coverage = new DytestCoverage(null);
        foreach (var row in Rows(profile, "registry"))
            coverage._parents[Name(row, "id")] = Text(row, "parent");
        foreach (var row in Rows(gate, "sources"))
            coverage._sources.Add((Pattern(row), coverage.Owners(row)));
        return coverage._sources.Count > 0 ? coverage : new DytestCoverage($"the gate in {ProfileName} lists no source");
    }

    public bool Covers(string path) => Measured.Contains(Path.GetExtension(path)) && Matching(path).Any();

    /// <summary>The features that own the files, which DYTEST takes as the ones to run.</summary>
    public IReadOnlyList<string> OwnersOf(IEnumerable<string> paths) =>
        [.. paths.SelectMany(Matching).SelectMany(source => source.Owners).Distinct().Order(StringComparer.Ordinal)];

    /// <summary>The feature at the top of the registry above this one: DYTEST runs, and names, whole families.</summary>
    public string Family(string feature)
    {
        for (var steps = 0; steps < _parents.Count; steps++)
        {
            if (!_parents.TryGetValue(feature, out var parent))
                break;
            if (parent == null)
                return feature;
            feature = parent;
        }
        throw new InvalidDataException($"the registry leads '{feature}' to no top feature");
    }

    private IEnumerable<(string Pattern, IReadOnlyList<string> Owners)> Matching(string path) =>
        _sources.Where(source => FileSystemName.MatchesSimpleExpression(source.Pattern, path, ignoreCase: false));

    private static JsonNode Parse(string text)
    {
        try
        {
            return JsonNode.Parse(text) as JsonObject ?? throw new InvalidDataException("it is not a JSON object");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException($"it is not JSON: {error.Message}");
        }
    }

    private static List<JsonNode> Rows(JsonNode node, string name) =>
        At(node, name) is JsonArray rows && rows.All(row => row is JsonObject)
            ? [.. rows.Select(row => row!)]
            : throw new InvalidDataException($"{name} is not a list of objects");

    private static string Name(JsonNode row, string name) =>
        Text(row, name) is { Length: > 0 } value ? value : throw new InvalidDataException($"an entry has no {name}");

    // DYTEST gives [ a meaning of its own; read here as a plain character, it would drop the files it matches unsaid.
    private static string Pattern(JsonNode row) =>
        Name(row, "pattern") is var pattern && pattern.IndexOfAny(['[', '\\']) < 0
            ? pattern
            : throw new InvalidDataException($"dydo merge cannot read the pattern '{pattern}': write it with * and ? only");

    private List<string> Owners(JsonNode row)
    {
        var owners = Items(row, "owners").Select(owner => Text(owner) ?? "").ToList();
        if (owners.Count == 0)
            throw new InvalidDataException($"the source '{Name(row, "pattern")}' has no owners");
        owners.ForEach(owner => Family(owner));
        return owners;
    }
}
