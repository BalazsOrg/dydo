namespace DynaDocs.Serialization;

using System.Text.Json.Serialization;
using DynaDocs.Models;

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SafeDeleteManifest))]
[JsonSerializable(typeof(UncommittedManifest))]
internal partial class SafeDeleteJsonContext : JsonSerializerContext;
