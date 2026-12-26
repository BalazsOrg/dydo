# Dydo.Analyzers

dydo's own Roslyn analyzers. The package carries only rules dydo wrote, for gaps no maintained
analyzer fills, and every rule is on at error. It releases with dydo, at dydo's version.

Turn it on in a project file:

```xml
<PackageReference Include="Dydo.Analyzers" Version="<dydo version>" PrivateAssets="all" />
```

Adopting it includes making the project pass it, in the same change.

## Rules

- **DYDA001: a comment is one of dydo DR 074's allowed forms.** Every comment in the code is
  `TODO(remove-when: <condition>)` on one line, `QUIRK(<upstream>): <reason>` on one line, a tool
  directive, or a doc comment on the published surface. Anything else fails the build.
  - **Tool directives:** a `#pragma warning disable` or `#pragma warning restore` line, with its
    reason in a trailing `//` comment, as in `#pragma warning disable CS0618 // Vendor shim.`; and
    a `// ReSharper disable …` or `// ReSharper restore …` comment, with its reason after ` -- `.
    The reason is at least one word with a letter. A `#pragma warning` with no `//` reason fails.
  - **Published surface:** an externally visible member of a project whose `IsPackable` is `true` or
    whose `PackageId` is set in the project. The doc comment holds at most 2 summary lines, plus one
    line per `<param>`, `<returns>` and `<exception>`. Inside any of them, and in the summary text,
    only the inline tags `<see>`, `<paramref>`, `<typeparamref>` and `<c>` may appear; no other tag
    is allowed, at any depth.
  - **Content:** paths, `file:line` references, commit hashes and the time words new, old, now,
    currently and "in a real implementation" fail inside every form. A path is a slash or backslash
    between path characters; a `./`, `../` or `~/` prefix, a variable such as `%TEMP%`, or a folder
    name such as `cache/`, with either slash; a drive or UNC prefix; a file name with a known
    extension; or a conventional extensionless file name such as `Dockerfile` or `Makefile`. A
    backslash counts wherever a letter, digit or dot leads it, so an escape such as `a\.b` fails
    too. A lone `\name` passes, since nothing tells it from an escape. URLs (balanced parentheses
    included), `mailto:` addresses, `owner/repo#N` references and the words `and/or` and `I/O` are
    not paths. A `QUIRK`'s upstream may name a bare file name such as `Node.js`, but not a path. A
    URL ends at white space, a quote, an angle bracket or a brace, at a square bracket outside an
    IPv6 host, and at a comma an explicit path such as `./src` follows. Percent-encode those
    characters inside one.
  - Generated code is not checked. Neither is a comment inside an `#if` branch the build leaves
    out: Roslyn gives an analyzer that branch as disabled text, not as comments.

The package's `build/Dydo.Analyzers.targets` hooks `build/Dydo.Analyzers.PublishedSurface.targets`
in after the project's `Directory.Build.targets`, which reads `IsPackable` and `PackageId` as the
project sets them, before the .NET SDK fills in its defaults, and hands them to the analyzer. If the
project replaces that hook, the build falls back to the values read before `Directory.Build.targets`,
kept only while the final ones still agree: `IsPackable=true` counts if the final `IsPackable` is
not `false` and the `PackageId` is unchanged, and a `PackageId` counts if it is unchanged or
differs from the `AssemblyName` the SDK would default it to.

Third-party rules worth adopting are recorded, with the line that turns each one on, in the
project's `dydo/reference/stacks/dotnet.md`.
