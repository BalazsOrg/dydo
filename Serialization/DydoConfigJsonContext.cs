namespace DynaDocs.Serialization;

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
[JsonSerializable(typeof(TokenLimitConfig))]
[JsonSerializable(typeof(SurveyConfig))]
internal partial class DydoConfigJsonContext : JsonSerializerContext { }
