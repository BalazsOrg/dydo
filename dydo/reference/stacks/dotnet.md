---
area: reference
type: reference
---

# .NET Stack Record

Lint rules for C# projects. Adopting a rule includes making the project pass it, in the same
change: the change that turns a rule on fixes every violation it reports. [Stack Records](./_stacks.md)
says how an entry is written.

## Tools

### StyleCop.Analyzers

- **Registry:** NuGet.
- **Add it:** in `Directory.Build.props`, inside an `<ItemGroup>`:

  ```xml
  <PackageReference Include="StyleCop.Analyzers" Version="<version>" PrivateAssets="all" />
  ```

- **Rules:** SA1201, SA1202, SA1203, SA1204, SA1402.

The project chooses the StyleCop version and ordering settings. SA1201 through SA1204 check
member declarations within the groups those settings define. Add the severity line for each
check you adopt. An explicit rule ID takes precedence
over `dotnet_analyzer_diagnostic.category-StyleCop.CSharp.OrderingRules.severity = none`.
If StyleCop is new to the project, the `none` lines in the SA1402 example let you start with
only the rules you select. If the project already uses StyleCop, keep its category settings.

StyleCop's own code fix applies SA1201 through SA1204. Use version 1.3.180 or later. The fix
keeps initializers in order only when two settings hold for every file it touches: the trait
order contains `kind`, and the member kind order is set explicitly. Add both in `.editorconfig`
under `[*.cs]`, below any ordering lines the project already has, so these win. They are
StyleCop's default traits and the predefined SA1201 order, so a project on the defaults keeps
the same check:

```ini
stylecop.ordering.elementOrder = kind, accessibility, constant, static, readonly
stylecop.ordering.memberKindOrder = field, constructor, destructor, delegate, event, enum, interface, extension, property, indexer, conversionOperator, operator, method, struct, class
```

A project with its own trait order may keep it, in any sequence, if it contains `kind`; without
`kind`, SA1201 checks no member kinds anyway. Other settings can override these. `elementOrder`
or `memberKindOrder` under `orderingRules` in a `stylecop.json` the project includes as an
`AdditionalFiles` item wins over `.editorconfig`, so set both there instead when the file has
either. Within one `.editorconfig`, the last matching line for a key wins, whichever section
holds it, and an `.editorconfig` closer to the file wins over its parents. Give each matching
section and nested file both lines, or remove its ordering lines. Don't run the fix until every
file's effective settings hold both. Then apply the fixes from the folder that holds the project
or solution:

```sh
dotnet format analyzers --diagnostics SA1201 SA1202 SA1203 SA1204 --severity error
```

With both settings, the fix never moves a field, event or auto-property initializer across
another in the same sequence, static or instance, so initializers keep their run order. It
withholds any such move, and moves across preprocessor directives or regions, and leaves their
diagnostics in place. Other moves in the same type still apply. Without them, the fix checks
only direct field dependencies and can reorder initializers.

The fix does move fields without an initializer, properties and methods, and it says nothing when
something reads them in their order. Before you run it, look for such types: a struct, or a class
with `LayoutKind.Sequential`, whose bytes native code or a cast reads; a `[ComImport]` interface;
and a type whose members reflection reads in order, as `System.Text.Json` does when it writes one.
Put this line above each, with your own reason, and the fix leaves the type alone:

```cs
#pragma warning disable SA1201, SA1202, SA1203, SA1204 // Native code reads the fields in this order.
```

Move a withheld member by hand, keeping the relative order within each initializer sequence.
For example, a public static field moved ahead of a private field it reads can capture the
private field's default value. If the required order conflicts with a dependency, resolve it
first. Make the build pass in the same change that enables the check.

### Roslynator.Analyzers

- **Registry:** NuGet.
- **Add it:** in `Directory.Build.props`, inside an `<ItemGroup>`:

  ```xml
  <PackageReference Include="Roslynator.Analyzers" Version="<version>" PrivateAssets="all" />
  ```

- **Rules:** RCS1060.

### dydo-check-structure

- **Registry.** A dydo release on GitHub. It is a command in `eslint-plugin-dydo`, a file on
  each release, from 4.0.0 on. The package requires Node.js 18.18.0 or later and declares
  ESLint 9 or later as a peer. The command runs independently of ESLint. Directory scans also
  need Git on `PATH`.
- **Add it.** If the project already has the package at its dydo version, reuse it. Otherwise
  add this line to `devDependencies` in `package.json`, where `<dydo version>`, both times, is
  the dydo release the project runs (`dydoVersion` in `dydo.json`), and install.

  ```json
  "eslint-plugin-dydo": "https://github.com/BalazsOrg/dydo/releases/download/v<dydo version>/eslint-plugin-dydo-<dydo version>.tgz"
  ```

- **Rules.** `folder-size` and `catch-all` in `backend` mode.

### .NET SDK code-style analyzers

- **Registry:** the .NET SDK; there is no package to add.
- **Add it:** in `Directory.Build.props`, inside a `<PropertyGroup>`. Without it the IDE rules
  report in the editor only, never in `dotnet build`:

  ```xml
  <EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>
  ```

- **Rules:** IDE0211.

### Dydo.Analyzers

- **Registry:** NuGet, published with every dydo release.
- **Add it:** in `Directory.Build.props`, inside an `<ItemGroup>`, where `<dydo version>` is the
  dydo release the project runs (`dydoVersion` in `dydo.json`):

  ```xml
  <PackageReference Include="Dydo.Analyzers" Version="<dydo version>" PrivateAssets="all" />
  ```

- **Rules:** DYDA001, the comment rule of dydo DR 074. The package line above turns it on at error;
  nothing else is needed. Every comment must be `TODO(remove-when: …)` or
  `QUIRK(<upstream>): …` on one line, a tool directive with a one-line reason of at least one word
  with a letter (`#pragma warning disable|restore` with a trailing `// reason`, or
  `// ReSharper disable|restore … -- reason`), or a doc comment on the published surface. The
  published surface is an externally visible member of a project whose `IsPackable` is `true` or
  whose `PackageId` is set in the project; the package's `build/` targets read both after the
  project's `Directory.Build.targets` and before the .NET SDK fills in its defaults. No form may
  hold a path, `file:line`, commit hash or time word. The rule reports only the clear ones, such as
  `./src`, `src/app/main` or `Parser.cs:42`. It does not catch `src/app`, `/etc` or `LICENSE:10`, nor
  read a comment inside an `#if` branch the build leaves out; review catches those. The package
  README has the full list. dydo writes a rule only for a gap no maintained rule fills.

## Rules

### SA1201: order members by kind

- **Tool** StyleCop.Analyzers
- **Why** Grouping members by kind keeps fields together so readers can find the state a type
  stores without searching through its methods.
- **Turn it on** in `.editorconfig` under `[*.cs]`.

  ```ini
  dotnet_diagnostic.SA1201.severity = error
  ```

### SA1202: order members by accessibility

- **Tool** StyleCop.Analyzers
- **Why** Putting public methods before private methods lets readers see the public API before
  its implementation details.
- **Turn it on** in `.editorconfig` under `[*.cs]`.

  ```ini
  dotnet_diagnostic.SA1202.severity = error
  ```

### SA1203: place constants before fields

- **Tool** StyleCop.Analyzers
- **Why** Keeping constants ahead of other fields makes compile-time values easy to distinguish
  from values initialized at runtime.
- **Turn it on** in `.editorconfig` under `[*.cs]`.

  ```ini
  dotnet_diagnostic.SA1203.severity = error
  ```

### SA1204: place static members before instance members

- **Tool** StyleCop.Analyzers
- **Why** Grouping static methods before instance methods makes it clear which operations
  callers can use without an instance.
- **Turn it on** in `.editorconfig` under `[*.cs]`.

  ```ini
  dotnet_diagnostic.SA1204.severity = error
  ```

### SA1402: one top-level type per file

- **Tool:** StyleCop.Analyzers.
- **Why:** each file holds one type, so no file clumps several together, DTOs for example. As a
  build error it fails every build, so no agent can skip it (dydo's DYD-1918). Alone it leaks
  twice, so it is adopted with RCS1060 and IDE0211, which close the two leaks.
- **Turn it on:** a `stylecop.json` beside `Directory.Build.props`, counting all five kinds of type
  (records count as class):

  ```json
  {
    "$schema": "https://raw.githubusercontent.com/DotNetAnalyzers/StyleCopAnalyzers/master/StyleCop.Analyzers/StyleCop.Analyzers/Settings/stylecop.schema.json",
    "settings": {
      "maintainabilityRules": {
        "topLevelTypes": ["class", "interface", "struct", "enum", "delegate"]
      }
    }
  }
  ```

  handed to the analyzer from `Directory.Build.props`, inside an `<ItemGroup>`:

  ```xml
  <AdditionalFiles Include="$(MSBuildThisFileDirectory)stylecop.json" />
  ```

  and in `.editorconfig`, under `[*.cs]`:

  ```ini
  dotnet_diagnostic.SA0001.severity = none
  dotnet_analyzer_diagnostic.category-StyleCop.CSharp.DocumentationRules.severity = none
  dotnet_analyzer_diagnostic.category-StyleCop.CSharp.LayoutRules.severity = none
  dotnet_analyzer_diagnostic.category-StyleCop.CSharp.MaintainabilityRules.severity = none
  dotnet_analyzer_diagnostic.category-StyleCop.CSharp.NamingRules.severity = none
  dotnet_analyzer_diagnostic.category-StyleCop.CSharp.OrderingRules.severity = none
  dotnet_analyzer_diagnostic.category-StyleCop.CSharp.ReadabilityRules.severity = none
  dotnet_analyzer_diagnostic.category-StyleCop.CSharp.SpacingRules.severity = none
  dotnet_analyzer_diagnostic.category-StyleCop.CSharp.SpecialRules.severity = none
  dotnet_diagnostic.SA1402.severity = error
  ```

  The category lines turn every other StyleCop rule off, so the package supplies exactly SA1402;
  the explicit SA1402 line outranks its category's `none`. SA0001 reports on the compilation, not a
  line, so its category setting does not reach it and it is turned off by id. The `none` lines are
  only for a project StyleCop is new to: a project that already runs other StyleCop rules adds the
  SA1402 line alone, because the category lines would turn those rules off.
- **Notes:** partial parts of one type and `file`-local types are allowed. Several parts of one
  type in one file are not enforced either way: they still hold one type. Mixing the plain and
  verbatim spellings of one name (`A` and `@A`) is unsupported. For non-file-local declarations,
  SA1402 compares identifier spellings and rejects the mix. No rule here checks that a file's
  name matches its type's name.

### RCS1060: declare each type in a separate file

- **Tool:** Roslynator.Analyzers.
- **Why:** SA1402 counts same-named types as parts of one type when the first is partial, whatever
  their generic arity, so `partial class A` beside `class A<T>` passes it. RCS1060 closes that
  leak, one of the two dydo found in its own build when it turned SA1402 on (DYD-1918).
- **Turn it on:** in `.editorconfig`, under `[*.cs]`:

  ```ini
  dotnet_analyzer_diagnostic.category-Roslynator.severity = none
  dotnet_diagnostic.RCS1060.severity = error
  ```

  The category line turns every other Roslynator rule off, so it is only for a project Roslynator
  is new to: a project that already runs other Roslynator rules adds the RCS1060 line alone.
- **Notes:** partial parts and `file`-local types are allowed. It rejects several parts of one type
  in one file only in some layouts, beside an extra `file` type or in separate namespace blocks,
  for example, so that case is not enforced either way.

### dydo-check-structure: C# folder size and catch-all names

- **Tool.** `dydo-check-structure backend` from the locally installed `eslint-plugin-dydo`.
- **Why.** A folder with more than 15 direct source files or a catch-all name makes it hard
  to find the code for one concept. Split it by concept. Subfolders have their own counts.

  The cap counts direct `.cs` files. The checker skips `bin/`, `obj/` and `Migrations/`
  at any depth. It flags `Services`, `Helpers`, `Utils`, `Common`, `Misc`, `Interfaces`,
  `Utilities`, `Extensions`, `Exceptions` and `Shared`.
  The checker matches whole folder names case-insensitively, including ancestor names.

- **Turn it on.** Choose each source root and check its full Git inventory, including
  unchanged files. For a root at `src/backend/`, add this line to `scripts` in the project's
  `package.json` and run `npm run check:structure:backend`. Fix all findings in the same change.

  ```json
  "check:structure:backend": "dydo-check-structure backend src/backend --source-root src/backend"
  ```

- **Notes.** The directory selects Git-tracked paths. Untracked files do not count. The source
  root defaults to the Git worktree root. Keep `--source-root` fixed when selecting a subtree
  so the checker still sees the selected folder and its ancestors below that root.
  For standard input, use `dydo-check-structure backend -` with a complete, nonempty
  `git ls-files -z` inventory relative to the source root. Exit 0 means no findings, 1 reports
  offending paths, and 2 signals a usage or input error, including an empty inventory.

### IDE0211: no top-level statements

- **Tool:** .NET SDK code-style analyzers, which need `EnforceCodeStyleInBuild`.
- **Why:** SA1402 skips a file that holds top-level statements, so any number of types could sit
  beside them. That is the second leak dydo found (DYD-1918). With top-level statements an error,
  an entry point is an explicit `Program.Main`.
- **Turn it on:** in `.editorconfig`, under `[*.cs]`:

  ```ini
  csharp_style_prefer_top_level_statements = false
  dotnet_diagnostic.IDE0211.severity = error
  ```

## Conventions for review

No lint checks these two. Each takes a judgement about the code, so review checks them.

- **Pure rules live in Domain.** Domain holds the rules that stay true regardless of the app: facts
  about the business, which take data and return an answer. Application holds the use cases, which
  load data, ask Domain for decisions, save the result and notify.
- **A type used by one file sits beside that file when it belongs to that file's concept.** A type
  already in its own concept's folder stays there, such as the entry point a command calls or one of
  a family of rules that a single file lists. When both sit loose in folders named for a kind, such
  as `Commands/` and `Services/`, their place is a shared folder named for the concept, not the
  caller's folder. Look for other users first, tests included.

## Related

- [Stack Records](./_stacks.md) - the entry format and the other stacks
