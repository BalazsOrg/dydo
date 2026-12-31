---
area: project
type: changelog
date: 2026-12-23
---

# DYD-2237 - dydo statechart runs on Ubuntu's own .NET

## Summary

`dydo statechart` picks its pinned Node and Java by the runtime name .NET reports. Microsoft's .NET
reports `linux-x64`; the one Ubuntu packages reports its release, such as `ubuntu.26.04-x64`, and was
refused on every Ubuntu release. dydo now reads `ubuntu.<release>-<architecture>` as
`linux-<architecture>`, so new releases need no change here. The pinned downloads and their checksums
are the same, and an architecture or system without pinned downloads, such as Alpine, is still refused.

## Files Changed

- `Services/Statechart/StatechartRuntime.cs`, `Services/Statechart/PosixStatechartOwner.cs` and
  `Commands/StatechartCommand.cs`
- `StatechartRuntimeTests.cs`, `StatechartPublicFlowTests.cs`, `StatechartManagedTests.cs`,
  `StatechartPosixLifecycleTests.cs`, `StatechartReadyTests.cs` and `StatechartStandIns.cs` in `DynaDocs.Tests/Statechart/`
- This entry
