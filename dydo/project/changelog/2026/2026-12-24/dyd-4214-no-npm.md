---
area: project
type: changelog
date: 2026-12-24
---

# DYD-4214 - dydo comes from NuGet, not npm

## Summary

From 4.0.0 on, dydo publishes nothing to npm, which stays at 3.5.1. `dotnet tool install -g dydo` is
the way to install it, and each GitHub release still carries the program for every platform. Balázs
decided it on 24 December 2026: keeping npm's setup alive cost more than it gave.

`eslint-plugin-dydo` was never on npm. It is now a file on each GitHub release, from 4.0.0 on, and
[the TypeScript stack record](../../../../reference/stacks/typescript.md#eslint-plugin-dydo) gives the
line that installs it. `checksums.txt` covers it like the other files. A test keeps the record's
address equal to the file the release carries.

`update-dydo` moves an npm install to NuGet or to the release's archive, from 4.0.0 on. The copy a 3.x
project has still runs `npm install -g dydo` and stays at 3.5.1, so the step below comes before it.

The npm launcher stays in the repository with its tests, so npm can come back by reverting the one
commit that took the job out of `release.yml`.

## Upgrade steps

For the 4.0.0 release entry.

1. **Before running `update-dydo`: move a dydo that came from npm** (`npm ls -g dydo` lists it). npm has
   no version after 3.5.1, and the project's own older `update-dydo` would keep it there. Run
   `dotnet tool install -g dydo`. It needs the .NET 10 SDK and .NET runtime 10.0.16 or a later 10.x;
   `dotnet --list-runtimes` shows yours. SDK 10.0.405 and 10.0.116 are the first to bring it. Without the
   SDK, put `dydo` from the release's archive for your platform on `PATH`; it needs no .NET. Then run
   `npm uninstall -g dydo`, open a new shell and check that `dydo version` prints the new release. Each
   teammate does this on their own machine. Change a script or CI job that installs dydo from npm the
   same way.

## Files Changed

- `.github/workflows/release.yml` and `DynaDocs.Tests/coverage/tests/test_release_gates.py`
- `README.md`, `npm/README.md` and `dydo/guides/getting-started.md`
- `dydo/reference/`: `about-dynadocs.md`, `coverage-tools-provisioning.md`, and in `stacks/` `_stacks.md`,
  `dotnet.md` and `typescript.md`; `Scaffold/dydo/reference/`: the same files but the provisioning page
- `skills/productivity/update-dydo/SKILL.md` and `resources/cli.md`
- `dydo/project/decisions/075-what-dydo-ships-stack-records-lint-packages-and-hooks.md`
