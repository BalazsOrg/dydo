---
area: project
type: changelog
date: 2026-12-24
---

# DYD-1221 - Mutation testing works in small on dydo

## Summary

DYTEST can now run a mutation campaign on dydo's own code. On `dydo test` a deliberately weak test left two survivors, one
more test row killed both, a second run gave the same answer, and a run that was stopped or had no tool never read as a
pass. A campaign takes about 100 seconds and 1.7 GB.

It is started by hand, with `DynaDocs.Tests/mutation/run.sh`, and no gate asks for it. The script puts a shield around the
campaign, because one of the first runs opened a text editor on the desktop: no display, no services of the machine, and
every disk read-only except `.dytest`. Without the shield, DYTEST starts nothing.

Two limits of DYTEST 0.2.0 remain. A run whose tests notice every fault still exits 1, and survivors are counted, not
named. [Mutation Testing](../../../../guides/testing-mutation.md) says how to read a result.

`dydo test` also has tests of its own that run inside the test process now. Its tests before that start the built `dydo`,
which a campaign never changes, so they could not have noticed any fault.

## Files Changed

- `DynaDocs.Tests/mutation/`, `DynaDocs.Tests/.config/dotnet-tools.json` (Stryker.NET 5.2.0) and `dytest.profile.json`
- `DynaDocs.Tests/packages.lock.json`, which `DynaDocs.Tests.csproj` now asks for, and `Directory.Build.props`.
  The lock also holds the packages of `DynaDocs.csproj`: whoever changes one of either commits it too
- `DynaDocs.Tests/Commands/TestCommandTests.cs` and `DynaDocs.Tests/Integration/GuardHook/FixtureRoot.cs`
- `dydo/guides/testing-mutation.md`, `_guides.md`, `turn-on-dytest.md` with its `Scaffold/` copy, and this entry
