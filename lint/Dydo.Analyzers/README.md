# Dydo.Analyzers

dydo's own Roslyn analyzers. The package carries only rules dydo wrote, for gaps no maintained
analyzer fills, and every rule is on at error. It releases with dydo, at dydo's version.

Turn it on in a project file:

```xml
<PackageReference Include="Dydo.Analyzers" Version="<dydo version>" PrivateAssets="all" />
```

Adopting it includes making the project pass it, in the same change.

Third-party rules worth adopting are recorded, with the line that turns each one on, in the
project's `dydo/reference/stacks/dotnet.md`.
