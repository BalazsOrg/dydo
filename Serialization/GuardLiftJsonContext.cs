namespace DynaDocs.Serialization;

using System.Text.Json.Serialization;
using DynaDocs.Models;

[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(GuardLiftEntry))]
internal partial class GuardLiftJsonContext : JsonSerializerContext { }
