---
area: project
type: changelog
date: 2026-12-29
---

# DYD-5222 - The function order fix keeps the order of a module's exports

## Summary

`eslint --fix` with `dydo/stepdown` puts callers above the functions they call. When both were exported, a CommonJS build then listed
the module's exports in another order, and a program that goes through them did something else. The rule now reports such an order,
says that the exports could change order, and changes nothing. Private functions still move, and types between the functions don't
hold them back. An exported value between them does.

The C# page no longer tells anybody to apply StyleCop's member order fix. That fix also changed the layout of a struct, the methods of
a COM interface, what a record prints and the JSON of a type, without a word. The four checks still report, and members are moved by
hand. A plain `dotnet format` applies the same fix, so the page gives the command that leaves these checks out.

## Files Changed

- `lint/eslint-plugin-dydo/rules/stepdown.mjs`
- `lint/eslint-plugin-dydo/test/stepdown-exports.test.mjs` (new)
- `dydo/reference/stacks/dotnet.md`, `dydo/reference/stacks/typescript.md` and their copies under `Scaffold/`
- `DynaDocs.Tests/StackRecords/DotnetMemberOrderFixTests.cs`
