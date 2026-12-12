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

- **Rules:** SA1402.

### Roslynator.Analyzers

- **Registry:** NuGet.
- **Add it:** in `Directory.Build.props`, inside an `<ItemGroup>`:

  ```xml
  <PackageReference Include="Roslynator.Analyzers" Version="<version>" PrivateAssets="all" />
  ```

- **Rules:** RCS1060.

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
  project's `Directory.Build.targets` and before the .NET SDK fills in its defaults. Paths, `file:line`, commit hashes and time words fail
  inside every form. dydo writes a rule only for a gap no maintained rule fills.

## Rules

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
  verbatim spellings of one name (`A` and `@A`) is unsupported: SA1402 compares the identifier's
  spelling, so it rejects the mix. No rule here checks that a file's name matches its type's name.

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

## Related

- [Stack Records](./_stacks.md) - the entry format and the other stacks
