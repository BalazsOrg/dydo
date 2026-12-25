---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4632, DYD-4633, DYD-4634, DYD-4660 - dydo statechart and a TMPDIR it cannot use

## Summary

- **DYD-4633.** On Linux, a `TMPDIR` that is missing, a file, behind a link or on a read-only file system got a
  wrong cause, such as `Unknown socket error`, or no remedy. The error now names the directory, the true cause
  and what `TMPDIR` needs to be. The line after it no longer speaks of "POSIX reservations".
- **DYD-4634.** A run with any unusable `TMPDIR`, one you cannot write to included, could leave an empty
  `.statechart-*` folder in dydo's state folder each time. It now removes the one it made. Folders left by
  earlier runs stay; delete the empty ones while no chart is running.
- **DYD-4660.** On Linux, a relative `TMPDIR` is answered with `it is not an absolute path`, and the error asks for the
  absolute path of a directory.
- **DYD-4632.** On a musl system that dydo does not know by name, a loaded glibc compatibility layer such as
  gcompat made dydo plan downloads for glibc. The system is now refused, as without the layer.

## Files Changed

- `StatechartRuntime.cs`, `StatechartScratch.cs`, `StatechartCleanup.cs`, `PosixStatechartOwner.cs`,
  `PosixStatechartLifetime.cs`, `PosixStatechartChannel.cs` and `PosixStatechartFiles.cs` in `Services/Statechart/`
- `StatechartRuntimeTests.cs`, `StatechartTemporaryStorageTests.cs` and `StatechartPosixLifecycleTests.cs` in
  `DynaDocs.Tests/Statechart/`
- This entry
