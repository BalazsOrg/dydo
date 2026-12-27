---
area: project
type: changelog
date: 2026-12-26
---

# DYD-2091 - The guard builds only the patterns a command could match

## Summary

For every shell call the guard built all its dangerous-command and nudge patterns, though a harmless command can match almost
none of them. Now each pattern built at run time names text that every match must hold, such as `mkfs`. When a command lacks it, the
guard neither builds nor runs the pattern. Only shell calls get faster; reading a file costs what it did.

No lasting difference between the old and the new answers was found in 2,332,641 comparisons. Seven differed at first and
agreed when repeated; those runs did not record why. A later run of 476,285 did record it. Four differed at first, each a
command of more than 160,000 characters on which the guard's time limit ran out. Such a command runs every pattern, before and after.

Median time of one guard call for `git status --short`, on a busy machine, next to reading a file. The times were measured
before the analyzer was split into files, on otherwise the same code:

| Installed as | Before | After | Reading a file, after |
|---|---|---|---|
| NuGet package | 461 ms | 169 ms | 207 ms |
| Native program | 227 ms | 13 ms | 12 ms |

A command longer than 16,384 characters, or one with any character outside ASCII, runs every pattern as before. So does a
project's own nudge from `dydo.json`. A test reads each pattern with .NET's own parser and proves that nothing it matches lacks
the named text, under each set of casing rules .NET has. It also fails when a new pattern names nothing and is not marked as
always run.

The nudge patterns with a lookaround also cost an exception on the first shell call of every process. They no longer throw it.

`Services/BashCommandAnalyzer.cs` was seven times over the size limit for one file. Its members now sit in files by concept in
`Services/BashAnalysis/`, moved without a change in a commit of their own.

## Files Changed

- `Services/BashCommandAnalyzer.cs`, split into `Services/BashAnalysis/BashCommandAnalyzer.*.cs`; `RequiredText.cs` beside them
- `Services/ConfigFactory.cs`, `Models/NudgeConfig.cs` and `Commands/GuardCommand.Nudges.cs`
- `DynaDocs.Tests/Services/`: `RequiredTextTests.cs`, `InstallNudgeTests.cs`, `StartupHook.cs`
- `DynaDocs.Tests/Integration/GuardShell/DenylistReadingTests.cs`
- `dydo/understand/guard-system-denylist.md`, the `explains` lists of five more pages, and this entry
