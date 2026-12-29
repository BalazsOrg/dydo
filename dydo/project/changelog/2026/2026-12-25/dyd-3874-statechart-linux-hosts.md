---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3874, DYD-897 - dydo statechart on other Linux distributions, and with a TMPDIR it cannot write

## Summary

- **DYD-3874.** `dydo statechart` refused the .NET that Fedora, RHEL, Arch and others build themselves, because
  it reports the distribution's name, such as `fedora.43-x64`. dydo now asks the C library it is running on. On
  glibc, any distribution's name plans the pinned `linux-<architecture>` downloads. Alpine, any other musl
  system and an architecture without pinned downloads are still refused.
- **DYD-897.** On Linux, a `TMPDIR` you cannot write to failed with a bare `Permission denied`. The error now
  names the directory and says to set `TMPDIR` to one you can write to. When the denied directory is the one
  dydo stages the chart in, the error names that one and leaves `TMPDIR` out. The exit code is still 2.

## Files Changed

- `StatechartRuntime.cs`, `StatechartScratch.cs`, `StatechartCleanup.cs`, `PosixStatechartOwner.cs`,
  `PosixStatechartChannel.cs` and `PosixStatechartFiles.cs` in `Services/Statechart/`
- `StatechartRuntimeTests.cs`, `StatechartTemporaryStorageTests.cs` and `StatechartPosixLifecycleTests.cs` in
  `DynaDocs.Tests/Statechart/`
- `dydo/reference/dydo-commands-utilities.md`, its copy under `Scaffold/`, and this entry
