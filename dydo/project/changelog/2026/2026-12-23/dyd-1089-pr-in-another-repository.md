---
area: project
type: changelog
date: 2026-12-23
---

# DYD-1089 - A PR in another repository can be opened from this one's session

## Summary

An agent that prepared a branch in another repository could not open its PR. The
[PR-ready check](../../../../understand/guard-system-enforcement.md#also-enforced) refused every call on
another repository and told the agent to run it from that repository's checkout, which a session bound to
this one cannot do. The agent can now name that checkout by its full path,
`env -C /full/path/to/checkout gh pr create --repo OWNER/REPO ...`. The guard then checks that checkout by
the rules it applies to its own, and the refusal gives this form. When the guard can't tell for certain
that the folder is a checkout of the named repository, it refuses as before, and says why a folder
named in this form won't do. The guard does not read the body file of a call behind `env`, so with one this
form meets the review-block warning once and passes on the retry, unless the project raised that nudge to
`block`.

The `guard-windows` CI job now also runs the two test classes for PRs whose branch sits in another checkout or
another repository, and may take 90 minutes instead of 60: recent runs took up to 46.

## Files Changed

- `Commands/GuardCommand.PrReady.cs`, `Services/PrCall.cs` and `Services/PrCallScanner.cs`
- `Services/PrCallScanner.BodyFile.cs`, moved unchanged out of `Services/PrCallScanner.cs`
- `DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesPrOtherRepositoryTests.cs`
- `.github/workflows/ci.yml`: two classes added to `GUARD_CLASSES`, and `guard-windows`' time limit
- `dydo/understand/guard-system-enforcement.md` and this entry
