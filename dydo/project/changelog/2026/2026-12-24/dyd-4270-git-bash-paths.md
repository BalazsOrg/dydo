---
area: project
type: changelog
date: 2026-12-24
---

# DYD-4270 - The guard knows a path in Git Bash's spelling

## Summary

On Windows, Git Bash writes `C:/Users/me/project` as `/c/Users/me/project`. The guard missed that spelling for
every rule named from the project's root, such as `dydo/index.md`, and for the guard lift's record. It now reads
both spellings alike. A folder really called `C:/c` is still another folder.

## Files Changed

- `Utils/PathUtils.cs`, `Services/OffLimitsService.cs`
- `Commands/GuardCommand.Lift.cs` and `Commands/GuardCommand.Paths.cs`
- `DynaDocs.Tests/Integration/GuardHook/GuardHookGitBashPathTests.cs`
- `.github/workflows/ci.yml`: that class added to `GUARD_CLASSES`
- `dydo/understand/guard-system-paths.md` and this entry
