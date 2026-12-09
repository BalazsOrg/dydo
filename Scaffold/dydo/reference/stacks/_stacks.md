---
area: reference
type: hub
---

# Stack Records

Lint rules a project can adopt, one page per stack. A page records third-party rules, and the dydo
lint package for its stack like any other tool. dydo bundles no third-party configuration and pins
no third-party package version: the project decides which rules to turn on and writes their lines
into its own config files
([dydo DR 075](https://github.com/BalazsOrg/dydo/blob/8ee12c3ec54c06054d93e668261111eb0874743d/dydo/project/decisions/075-what-dydo-ships-stack-records-lint-packages-and-hooks.md)
§2 and §3).

## Adopting a rule

Adopting a rule includes making the project pass it, in the same change. The change that turns a
rule on fixes every violation it reports; a rule the project cannot pass yet is not adopted yet
(DR 075 §4).

## Pages

- [.NET](./dotnet.md) - C# rules from StyleCop, Roslynator and the .NET SDK, and `Dydo.Analyzers`
- [TypeScript](./typescript.md) - ESLint rules, a stylelint setting for CSS, and `eslint-plugin-dydo`
- [Python](./python.md) - no rules recorded yet

## Entry format

Each page opens with what adopting a rule takes, then holds a `## Tools` and a `## Rules` section.
A new entry copies the shape of the entries beside it.

A **tool entry** is an H3 named for the package, with:

- **Registry:** where the package comes from (NuGet, npm, PyPI), or the SDK that ships it.
- **Add it:** the exact lines that reference it, and the file they go in. A third-party version
  reads `<version>`, the project's choice; a dydo package's version reads `<dydo version>`.
- **Rules:** the rule entries it provides on this page. A dydo package lists the rules it carries,
  each on at error once the package is added, and none until dydo ships one.

A **rule entry** is an H3 `<rule id>: <what it enforces>`, with:

- **Tool:** the tool entry that provides it.
- **Why:** what the rule buys the project, and what fails without it.
- **Turn it on:** the exact lines, and the file they go in.
- **Notes:** optional; what the rule allows, misses, or needs beside it.

## Related

- [Coding Standards](../../guides/coding-standards.md) - the project's rules, some enforced by these records
- [Reference](../_reference.md) - the reference hub
