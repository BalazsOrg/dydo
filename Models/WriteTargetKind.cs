namespace DynaDocs.Models;

/// <summary>
/// How a call touches a write target: a Claude write tool's own path, or one header of a Codex
/// apply_patch.
/// </summary>
public enum WriteTargetKind { ToolPath, Add, Update, Delete, MoveTo }
