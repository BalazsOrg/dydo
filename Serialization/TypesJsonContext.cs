namespace DynaDocs.Serialization;

using System.Text.Json;
using System.Text.Json.Serialization;

[JsonSourceGenerationOptions(
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(string[]))]
internal partial class TypesJsonContext : JsonSerializerContext { }
