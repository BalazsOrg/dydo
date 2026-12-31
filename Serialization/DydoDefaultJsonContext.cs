namespace DynaDocs.Serialization;

using System.Text.Json.Serialization;
using DynaDocs.Models;

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(HookInput))]
[JsonSerializable(typeof(ToolInputData))]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal partial class DydoDefaultJsonContext : JsonSerializerContext { }
