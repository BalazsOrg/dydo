---
area: project
type: changelog
date: 2026-12-26
---

# DYD-4871 - dotnet tool installs a native dydo on Linux and macOS

## Summary

The guard starts dydo anew for every tool call, and .NET compiled the same code again each time. On Linux and macOS, x64 and arm64,
`dotnet tool` now installs a native program instead, the same one the release archives hold. On a busy Linux machine a guard call
for reading a file took 14 ms with it and 260 ms with the earlier package.

`dydo` on NuGet is now a small package that names one package per platform, and `dotnet tool` fetches the right one. The command
to install or update stays the same. Alpine Linux and every platform not named get the program that runs on the installed .NET, as
before. So does Windows: for a native tool `dotnet tool` installs `dydo.cmd`, which Git Bash, where Claude Code runs its hooks,
does not find as `dydo`, and the guard would not run.

The native program has .NET compiled in, as the release archives do. A .NET security fix reaches it with the next dydo release, not
with an update of .NET on the machine.

The Linux programs, in the packages and in the release archives, are now linked in the image .NET 10 itself is built in. They start
on every Linux .NET 10 supports, from glibc 2.27 on. The archives of 3.6.0 needed glibc 2.34 and did not start on Red Hat 8.

The release pushes the platform packages first and `dydo` last, once NuGet hands out every one of them. When a release stops half
way, everyone keeps the version they have.

## Upgrade steps

None: `dotnet tool update -g dydo`.

## Files Changed

- `ToolPackages.targets` (new), `DynaDocs.csproj` and `Notices.targets`
- `lint/linux-dotnet.sh`, `lint/pack-tool.sh` and `lint/push-tool.sh` (new), and `lint/check-packages.sh`
- `.github/workflows/release.yml` and `.github/workflows/ci.yml`
- `DynaDocs.Tests/coverage/tests/`: `test_push_tool.py` and `test_check_packages.py` (new, the second moved out of
  `test_release_gates.py`)
- `README.md`, `dydo/guides/getting-started.md`, both copies of `about-dynadocs.md` and
  `skills/productivity/update-dydo/resources/cli.md`: what each system gets
- `dydo/reference/coverage-tools-provisioning.md`: what each distribution runs on
- `third-party-notices/` and `npm/third-party-notices/`: `dotnet.md` and `README.md`
