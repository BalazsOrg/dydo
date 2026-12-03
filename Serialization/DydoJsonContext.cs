namespace DynaDocs.Serialization;

using System.Text.Json;
using System.Text.Json.Serialization;
using DynaDocs.Models;

// RespectNullableAnnotations: an explicit null in a member the model declares non-null, such as
// structure.root or nudges, is a malformed dydo.json, not a default.
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectNullableAnnotations = true)]
[JsonSerializable(typeof(DydoConfig))]
[JsonSerializable(typeof(StructureConfig))]
[JsonSerializable(typeof(Dictionary<string, string>))]
[JsonSerializable(typeof(Dictionary<string, bool>))]
[JsonSerializable(typeof(NudgeConfig))]
[JsonSerializable(typeof(List<NudgeConfig>))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(TestingConfig))]
[JsonSerializable(typeof(ArchiveConfig))]
internal partial class DydoConfigJsonContext : JsonSerializerContext { }

/// <summary>
/// JSON serializer context for types that use default naming (PascalCase)
/// or explicit JsonPropertyName attributes.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(HookInput))]
[JsonSerializable(typeof(ToolInputData))]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal partial class DydoDefaultJsonContext : JsonSerializerContext { }

/// <summary>
/// Lenient JSON context for hand-edited dydo files that may contain
/// comments or trailing commas (e.g. _system/types.json).
/// </summary>
[JsonSourceGenerationOptions(
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(string[]))]
internal partial class TypesJsonContext : JsonSerializerContext { }
