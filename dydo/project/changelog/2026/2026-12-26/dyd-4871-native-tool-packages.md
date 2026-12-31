---
area: project
type: changelog
date: 2026-12-26
---

# DYD-4871 - dotnet tool installs a native dydo on Linux and macOS

## Summary

The guard starts dydo anew for every tool call, and .NET compiled the same code again each time. On Linux and macOS, x64 and arm64,
`dotnet tool` now installs a native program instead, the same one the release archives hold. On a busy Linux machine a guard call
for reading a file took 14 ms with it, and 260 ms with the same code in the earlier kind of package.

`dydo` on NuGet is now a small package that names one package per platform, and `dotnet tool` fetches the right one. The command
to install or update stays the same. Alpine Linux and every platform not named get the program that runs on the installed .NET, as
before. So does Windows: for a native tool `dotnet tool` installs `dydo.cmd`, which Git Bash, where Claude Code runs its hooks,
does not find as `dydo`, and the guard would not run.

The native packages have .NET compiled in, as the release archives do. A .NET security fix reaches both with the next dydo release, not
with an update of .NET on the machine. Where dydo runs on the installed .NET, an update of .NET is enough.

The Linux programs, in the packages and in the release archives, are now linked in the image .NET 10 itself is built in. They start
on Linux with glibc 2.27 or later, on x64 and arm64. The archives of 3.6.0 needed glibc 2.34 and did not start on Red Hat 8.

What the release publishes has been started. From the very files that go out, each release archive and each native package starts on a
machine of its kind, and the packages that run on the installed .NET start on Linux x64 and arm64, with .NET 10.0.16 and with an older .NET 10. In each case dydo
sets up a project, checks it, and its guard refuses a call. A second check covers what such a start cannot show: the glibc that a
Linux program needs, that a native program is for the system and processor its package names, the list of files, and the licence
texts. The release then pushes the platform packages first and `dydo` last, once
NuGet hands out every one of them with the contents that were checked. When a release stops half way, everyone keeps the version they have.

## Upgrade steps

- **On Windows, Alpine Linux, and any processor but x64 and arm64, look first:** `dotnet --list-runtimes` should show
  Microsoft.NETCore.App 10.0.16 or a later 10.x. What dydo does on an older one is in
  [DYD-4953](../2026-12-28/dyd-4953-start-on-an-older-dotnet.md).
- `dotnet tool update -g dydo`, then `dydo version` prints the new version. After an update that was cut off, run it again.
- A NuGet mirror that holds `dydo` now also needs `dydo.any` and the `dydo.<platform>` packages, all in the same version.

## Files Changed

- `ToolPackages.targets` (new), `DynaDocs.csproj` and `Notices.targets`
- `lint/`: `linux-dotnet.sh`, `pack-tool.sh`, `push-tool.sh`, `start-tool.sh` and `dotnet-notices.sha256` (new), and
  `check-packages.sh`
- `.github/workflows/release.yml` and `.github/workflows/ci.yml`
- `DynaDocs.Tests/coverage/tests/`: `test_push_tool.py`, `test_start_tool.py` and `test_check_packages.py` (new, the last moved out of
  `test_release_gates.py`), and `DynaDocs.Tests/Workflow/ViewerPackTests.cs`
- `README.md`, `npm/README.md`, `dydo/guides/getting-started.md`, both copies of `about-dynadocs.md` and
  `skills/productivity/update-dydo/resources/cli.md`: what each system gets
- `dydo/reference/coverage-tools-provisioning.md`: what each distribution runs on
- `third-party-notices/` and `npm/third-party-notices/`: `dotnet.md` and `README.md`
