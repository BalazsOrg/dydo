namespace DynaDocs.Serialization;

using System.Text.Json.Serialization;
using DynaDocs.Models;

/// <summary>The guard lift record: one compact JSON object per line.</summary>
[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(GuardLiftEntry))]
internal partial class GuardLiftJsonContext : JsonSerializerContext { }
