namespace DynaDocs.Serialization;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>
/// Lenient JSON context for hand-edited dydo files that may contain
/// comments or trailing commas (e.g. _system/types.json).
/// </summary>
[JsonSourceGenerationOptions(
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(string[]))]
internal partial class TypesJsonContext : JsonSerializerContext { }
