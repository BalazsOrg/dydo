namespace DynaDocs.Services.Merge;

using System.Text.Json;
using System.Text.Json.Nodes;
using static GitHubJson;

/// <summary>
/// Which source files a commit's <c>dytest.profile.json</c> has DYTEST check, read as DYTEST 0.2.0 reads it: the files
/// <c>gate.sources</c> lists and <c>gate.exclusions</c> does not, of the types it measures.
/// </summary>
internal sealed class DytestCoverage
{
    public const string ProfileName = "dytest.profile.json";

    /// <summary>A key given twice is an error, never one of its two values: DYTEST and dydo could pick different ones.</summary>
    public static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false };

    // The types DYTEST's producers measure. A listed file of another type can never get a green.
    private static readonly HashSet<string> Measured =
        new([".py", ".cs", ".ts", ".tsx", ".mts", ".cts", ".js", ".jsx", ".mjs", ".cjs"], StringComparer.Ordinal);

    // The kinds of source DYTEST lets a profile leave out; it refuses a profile that names another.
    private static readonly HashSet<string> Excludable = new(["generated", "vendor", "minified"], StringComparer.Ordinal);

    private readonly Dictionary<string, string?> _parents = [];
    private readonly List<(string Pattern, IReadOnlyList<string> Owners)> _sources = [];
    private readonly List<string> _excluded = [];
    private readonly List<string> _testRoots = [];

    private DytestCoverage(string? nothing) => Nothing = nothing;

    /// <summary>Why the profile covers no file at all; null when it lists some.</summary>
    public string? Nothing { get; }

    /// <param name="text">The profile's text; null when there is none.</param>
    /// <exception cref="InvalidDataException">The profile cannot be read, so what it covers is unknown.</exception>
    public static DytestCoverage Read(string? text)
    {
        if (text == null)
            return new DytestCoverage($"this project has no {ProfileName}");
        try
        {
            return Read(Parse(text));
        }
        catch (InvalidOperationException)
        {
            // .NET's word for half of a character that JSON writes as two.
            throw new InvalidDataException("it holds text that is not Unicode");
        }
    }

    // While the gate is on, a mistake found here is an error: read as "covers nothing", it would let listed source pass unasked. DYTEST
    // refuses more than this looks for, such as a gate field it does not know.
    private static DytestCoverage Read(JsonObject profile)
    {
        if (!profile.ContainsKey("gate"))
            return new DytestCoverage($"{ProfileName} has no gate");
        if (profile["gate"] is not JsonObject gate)
            throw new InvalidDataException("gate is not an object");
        if (gate["enabled"] is not JsonValue value || !value.TryGetValue<bool>(out var enabled))
            throw new InvalidDataException("gate.enabled is not true or false");
        if (!enabled)
            return new DytestCoverage($"the gate in {ProfileName} is turned off");
        var coverage = new DytestCoverage(null);
        foreach (var row in Rows(profile, "registry"))
            coverage._parents[Name(row, "id")] = Text(row, "parent");
        foreach (var row in Rows(gate, "sources"))
            coverage._sources.Add((Pattern(row), coverage.Owners(row)));
        if (gate.ContainsKey("exclusions"))
            coverage._excluded.AddRange(Rows(gate, "exclusions").Select(Excluded));
        coverage._testRoots.AddRange(Items(profile, "routes").SelectMany(route => Items(route, "test_roots")).Select(folder => Text(folder)).OfType<string>());
        return coverage._sources.Count > 0 ? coverage : new DytestCoverage($"the gate in {ProfileName} lists no source");
    }

    /// <summary>Covers nothing, for this reason: a profile that could not be read, where that decides nothing.</summary>
    public static DytestCoverage Unread(string why) => new(why);

    /// <summary>Whether DYTEST can check files of this type at all.</summary>
    public static bool Measures(string path) => Measured.Contains(Path.GetExtension(path));

    public bool Covers(string path) =>
        Measures(path) && Matching(path).Any() && !_excluded.Exists(pattern => PythonGlob.IsMatch(path, pattern));

    /// <summary>Whether the file is one of the tests DYTEST runs, which it judges by their tags and not as source.</summary>
    public bool IsTest(string path) => _testRoots.Exists(folder => folder == "." || path == folder || path.StartsWith(folder.TrimEnd('/') + "/", StringComparison.Ordinal));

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
        _sources.Where(source => PythonGlob.IsMatch(path, source.Pattern));

    private static JsonObject Parse(string text)
    {
        try
        {
            return JsonNode.Parse(text, documentOptions: Strict) as JsonObject ?? throw new InvalidDataException("it is not a JSON object");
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
        Text(row, name) is { Length: > 0 } value ? value : throw new InvalidDataException($"an entry's {name} is missing or is no text");

    private static string Pattern(JsonNode row) =>
        Name(row, "pattern") is var pattern && !pattern.Contains('\\') && !pattern.Contains(':') && !pattern.Split('/').Any(part => part is "" or "." or "..")
            ? pattern
            : throw new InvalidDataException($"DYTEST refuses the pattern '{pattern}': write it from the project's root, with / between folders and without . or ..");

    private static string Excluded(JsonNode row)
    {
        var pattern = Pattern(row);
        if (Text(row, "kind") is not { } kind || !Excludable.Contains(kind))
            throw new InvalidDataException($"the exclusion of '{pattern}' is not of the kind generated, vendor or minified");
        _ = Name(row, "reason");
        return row.AsObject().Count == 3
            ? pattern
            : throw new InvalidDataException($"the exclusion of '{pattern}' has a field DYTEST does not know");
    }

    private List<string> Owners(JsonNode row)
    {
        var owners = Items(row, "owners").Select(owner => Text(owner) ?? "").ToList();
        if (owners.Count == 0)
            throw new InvalidDataException($"the source '{Name(row, "pattern")}' has no owners");
        owners.ForEach(owner => Family(owner));
        return owners;
    }
}
