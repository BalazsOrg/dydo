---
area: project
type: changelog
date: 2026-12-28
---

# DYD-4953 - dydo starts on an older .NET 10, warns, and keeps off the network there

## Summary

This is for Windows, Alpine Linux, and any processor but x64 and arm64, where dydo runs on the installed .NET. Since
[DYD-4589](../2026-12-25/dyd-4589-dotnet-10-0-16.md) it asked for 10.0.16 and did not start on an older .NET 10. `dotnet tool update`
reports success all the same, and a guard that does not start stops nothing. Now dydo starts on any .NET 10:

- **The guard works.** On an older .NET it answers as on a current one: the same stdout, stderr and exit code. No guard rule changed.
- **dydo warns.** Every other command prints one `WARNING:` line on stderr that names the runtime and the cure. Only
  `dydo _complete`, which a shell calls for its completions, does not.
- **The commands that use the network refuse to run:** `dydo map`, `dydo survey`, `dydo usage`, `dydo merge` and
  `dydo statechart resume`. Each says so by name, with the cure, and exits 2.

The older runtimes have a hole in their certificate checks (CVE-2026-133284), and dydo sends API keys over such connections. Before,
.NET itself kept dydo off them. Now dydo's own code does, in one place, `Services/NetworkGate.cs`. A version it cannot read, or does not
know to have the fix, counts as old. .NET 11, on which dydo runs only when you tell .NET to, has the fix from 11.0.1 on.

A connection within the machine counts as network too. That holds for the server of `dydo map`, which had a hole of its own before
10.0.15 (CVE-2026-109475), and for `dydo usage`, which sends a key to a program on the same machine. Programs that dydo starts, such as
`git` and `gh`, bring their own TLS and run as always.

The older runtimes keep their other known holes. Two of them let crafted JSON slow .NET down (CVE-2026-128145 and CVE-2026-136570),
and the guard reads JSON. So install the newer runtime soon.

The native programs for Linux and macOS, and the release archives, hold .NET 10.0.16, so nothing changes there.

## Proof

- One test reads the compiled code of dydo and of every library it ships. It has a list of the assemblies that code may use, and
  anything else outside the gate fails: .NET's network assemblies, and also those that read XML or data and fetch an address by
  themselves. Members of the listed assemblies that take an address or name another machine fail too. It is tried on eighteen
  ways around the gate, among them a socket, a client made by its type, `DataSet.ReadXml` and a call into libc.
- One test starts dydo on an older .NET and tries each of the gate's three doors. All three refuse.
- On a real .NET 10.0.14, alone in a folder of its own, dydo starts, five commands refuse, and the guard's answers to nine kinds of
  call are byte for byte those on 10.0.16. CI does the same on 10.0.11, which SDK 10.0.303 brings.

The first test does not see a call by reflection, a file on a network share, or what a started program or a native library does.
A dydo that somebody changed, or runs with other .NET settings, is outside all of this.

The release's start check reads what each package asks .NET for, and refuses one that would not start on every .NET 10.

## Upgrade steps

- Where dydo runs on your .NET, `dotnet --list-runtimes` should show Microsoft.NETCore.App 10.0.16 or a later 10.x. SDK 10.0.405 and
  10.0.116 bring it. When `dydo version` prints no warning, there is nothing to do.
- With no .NET 10 runtime at all, dydo still does not start, and the guard is off.

## Files Changed

- `Services/NetworkGate.cs` (new), and its callers: `Program.cs`, `MapCommand.cs`, `SurveyCommand.cs`, `UsageCommand.cs` and
  `MergeCommand.cs` in `Commands/`, `Services/Map/MapServer.cs`, `Services/Merge/LinearReviewTickets.cs`,
  `StatechartFlow.cs` and `StatechartDownloads.cs` in `Services/Statechart/`, and `Services/Usage/UsageProxyClient.cs`
- `DynaDocs.csproj`: the runtime that dydo asks .NET for
- `lint/start-tool.sh` and its test: the release starts these packages on an older .NET too, and checks what they ask for
- `DynaDocs.Tests/`: `Services/NetworkGateTests.cs`, `Services/NetworkUse.cs` and `EndToEnd/OldRuntimeProcessTests.cs` (new),
  `Services/StartupHook.cs`, `EndToEnd/EndToEndProject.cs` and `coverage/dotnet-platforms.json`: Windows runs the start, the
  guard and the refusals too
- `README.md`, `npm/README.md`, `dydo/guides/getting-started.md`, both copies of `about-dynadocs.md`,
  `skills/productivity/update-dydo/resources/cli.md`, `dydo/reference/dydo-commands-utilities.md`,
  its Scaffold copy, `dydo/reference/coverage-tools-provisioning.md`, `dydo/guides/testing-facade.md` and
  `dydo/guides/adding-a-command.md`
