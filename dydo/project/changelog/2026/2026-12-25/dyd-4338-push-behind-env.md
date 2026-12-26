---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4338 - A push behind `env -C` is judged in the folder it runs in

## Summary

`env -C <folder> git push` runs git in that folder, but the guard looked at the branch in the folder the call
started from. An agent could so update another checkout's default branch without a refusal. The guard now follows
`env -C` and `--chdir`, in the spellings that GNU's `env` or uutils' takes, and judges the push there too. Where another
variable or a substitution names the folder, it judges the call's own folder, as before. The
[guard guide](../../../../understand/guard-system-enforcement.md#also-enforced) names the other ways to move a push
that the guard does not follow.

Each line is now read twice: once as the guard always read it, and once with the home and the current folder filled
in. A line is refused when either reading refuses it, so what the second reading cannot make out no longer hides a push
or a merge that the first one sees (DYD-4313, DYD-4377). A substitution can still hide one from both, as the guide says
(DYD-4764). No refusal is taken away: from a checkout on the default branch, `env -C <folder> git push`
stays refused, and `git -C <folder> push` is the way to push another checkout's feature branch (DYD-4544).

## Files Changed

- `Services/EnvCall.cs`, new
- `Services/PrCallScanner.MergeRoutes.cs`, `Services/CommandPosition.cs` and `Commands/GuardCommand.MergeRoutes.cs`
- `DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesPushFolderTests.cs`
- `dydo/understand/guard-system-enforcement.md` and this entry
