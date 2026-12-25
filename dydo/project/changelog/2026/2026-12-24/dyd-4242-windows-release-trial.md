---
area: project
type: changelog
date: 2026-12-24
---

# DYD-4242 - The release's checks run on Windows

## Summary

The first trial run of the release workflow failed on Windows. No dydo command changes here: what failed
was one check and a number of tests.

- **The clones check could not start its tool.** It passed every path of the tree as an argument, more
  than Windows takes on one command line. It now passes them in a file, with the same findings.
- **Two tests of the npm launcher expected too much of Windows.** When the launcher is killed, Windows
  ends dydo with it, before dydo can say that it noticed; the test now accepts that there, and still
  fails when dydo stays alive. Unpacking the Windows archive with PowerShell takes longer than the 15
  seconds the test allowed; it now gets two minutes there.
- **The archive tests now skip on Windows and say why.** Their stand-ins for `git`, `gh` and `ssh` are
  shell scripts, which Windows cannot start. Balázs decided on 16 December 2026 that `dydo archive` is
  not tested there.
- **The other tests failed for reasons of their own:** paths written with backslashes in a bash command,
  a folder deleted while a process worked in it, line endings, and Windows folders hidden from NuGet.

Two `CleanTargetTests` cases, about T3's worktrees, failed because the test moves a home folder that
Windows does not. DYD-1261 should cure them, as dydo now also knows T3's folder by its path; no run on
Windows has shown it yet.

## Files Changed

- `DynaDocs.Tests/coverage/gate_clones.py` and `DynaDocs.Tests/coverage/tests/test_gates_clones.py`
- `DynaDocs.Tests/Integration/Archive/`, `DynaDocs.Tests/Integration/GuardHook/` and
  `DynaDocs.Tests/Integration/GuardShell/GuardShellNudgeOrderTests.cs`
- `DynaDocs.Tests/Merge/MasterRouteTests.cs`, `DynaDocs.Tests/StackRecords/DotnetMemberOrderFixTests.cs`
  and `DynaDocs.Tests/Workflow/ViewerPackTests.cs`
- `npm/test/`
