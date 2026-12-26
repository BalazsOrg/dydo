namespace DynaDocs.Serialization;

using System.Text.Json.Serialization;
using DynaDocs.Models;

/// <summary>
/// JSON serializer context for types that use default naming (PascalCase)
/// or explicit JsonPropertyName attributes.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(HookInput))]
[JsonSerializable(typeof(ToolInputData))]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal partial class DydoDefaultJsonContext : JsonSerializerContext { }
