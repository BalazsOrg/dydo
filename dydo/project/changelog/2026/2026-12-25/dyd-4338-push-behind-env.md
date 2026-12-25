---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4338 - A push behind `env -C` is judged in the folder it runs in

## Summary

`env -C <folder> git push` runs git in that folder, but the guard looked at the branch in the folder the call
started from. An agent could so update another checkout's default branch without a refusal, and an honest push of
a feature branch was refused when the call started from a checkout on the default branch. The guard now follows
`env -C` and `--chdir`, in every spelling `env` takes, and judges the push there. A folder named through another
variable or a substitution is still not judged, and the
[guard guide](../../../../understand/guard-system-enforcement.md#also-enforced) names the other ways to move a push
that the guard does not follow.

## Files Changed

- `Services/EnvCall.cs`, new
- `Services/PrCallScanner.MergeRoutes.cs`, `Services/CommandPosition.cs` and `Commands/GuardCommand.MergeRoutes.cs`
- `DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesPushFolderTests.cs`
- `dydo/understand/guard-system-enforcement.md` and this entry
