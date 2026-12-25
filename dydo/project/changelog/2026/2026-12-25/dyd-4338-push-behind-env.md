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
`env -C` and `--chdir`, in every spelling that GNU's `env` or uutils' takes, and judges the push there. Where another
variable or a substitution names the folder, it judges the call's own folder, as before. The
[guard guide](../../../../understand/guard-system-enforcement.md#also-enforced) names the other ways to move a push
that the guard does not follow.

Each line is now read twice: once as the guard always read it, and once with the home and the current folder filled
in. A line is refused when either reading refuses it, so a substitution in the line no longer hides a push or a merge
(DYD-4313, DYD-4377). The one refusal the second reading takes away is the one above: a line that is only
`env -C <folder> git push`, with the folder written out and on a feature branch.

## Files Changed

- `Services/EnvCall.cs`, new
- `Services/PrCallScanner.MergeRoutes.cs`, `Services/CommandPosition.cs` and `Commands/GuardCommand.MergeRoutes.cs`
- `DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesPushFolderTests.cs`
- `dydo/understand/guard-system-enforcement.md` and this entry
