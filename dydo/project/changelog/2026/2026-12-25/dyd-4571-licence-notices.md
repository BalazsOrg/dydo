---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4571 - dydo ships its licence and the notices for what is in it

## Summary

Each release archive now holds dydo's `LICENSE` and the folder `third-party-notices/` beside the program;
before, it held the program alone. The NuGet package holds the licence too. New notices cover the .NET
libraries in both: Markdig, CsToml, System.CommandLine and System.IO.Hashing, and the .NET runtime that is
compiled into the archives' program. .NET's notices for its own third-party code are copied from the .NET
package that ships. The release fails when an archive or the package lacks any of this, or when an archive's
viewer has lost elkjs's copyright headers. A test fails when the viewer bundles a package that no notice names.

The notice for elkjs, which lays out the `dydo map`, named the wrong copyright holder. It now names Kiel
University and others, as elkjs's own files do. It also names the libraries compiled into elkjs's worker,
which had no notice: the Eclipse Layout Kernel, the Eclipse Modeling Framework, Xtext, Guava, GWT and the
Xerces regular expressions. The texts of the Eclipse Public License 2.0 and the Apache License 2.0 are
beside it. The viewer's script keeps elkjs's copyright headers, which its build used to drop.

The notice for d3 gave one licence and one span of years for nine modules. `d3-ease` is under the BSD
3-Clause License and also names Robert Penner; the other modules' years are their own.

Every licence text and holder comes from the files of the bundled versions.

## Upgrade steps

None.

## Files Changed

- `third-party-notices/` and `npm/third-party-notices/`: `README.md`, `classcat.md`, `d3.md`, `elkjs.md`, and
  the new `apache-2.0.md`, `cstoml.md`, `dotnet.md`, `epl-2.0.md` and `markdig.md`
- `Notices.targets` (new), `DynaDocs.csproj` and `viewer/vite.config.ts`
- `lint/check-packages.sh`, `.github/workflows/release.yml`, and `test_release_gates.py` and
  `test_viewer_notices.py` in `DynaDocs.Tests/coverage/tests/`
