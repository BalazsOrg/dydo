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

`update-dydo` moves an npm install to NuGet. Before, it would have run `npm install -g dydo` and stayed
at 3.5.1.

The npm launcher stays in the repository with its tests, so npm can come back by reverting the one
commit that took the job out of `release.yml`.

## Upgrade steps

For the 4.0.0 release entry.

1. **dydo installed from npm** (`npm ls -g dydo` lists it): npm has no version after 3.5.1. Run
   `npm uninstall -g dydo`, then `dotnet tool install -g dydo`. This needs the .NET 10 SDK; without it,
   put `dydo` from the release's archive for your platform on `PATH`. Open a new shell and check that
   `dydo version` prints the new release. Each teammate does this on their own machine. Change a
   script or CI job that runs `npm install -g dydo` the same way.
