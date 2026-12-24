---
area: guides
type: guide
---

# Turn on DYTEST

DYTEST runs a project's tests and remembers which tree they passed on. Once it is on, `dydo merge` lands a change to
the source you list only when DYTEST is green for the tree that lands. A project that never turns it on merges as
before, with a note that nothing was covered.

This page takes a .NET project with xUnit tests, on Linux, from nothing to its first covered merge. Start small: one
source file and its tests. Everything you don't list stays "not covered". For Python and TypeScript, use the routes
in DYTEST's own `docs/install.md`.

## 1. Install it, once per machine

You need Git, pipx, Python 3.13 or later and the .NET 10 SDK. The DYTEST repository is private, so Git needs access
to it.

```bash
pipx install --force 'git+https://github.com/BalazsOrg/dytest.git@v0.2.0'
dytest --version                               # dytest 0.2.0
dytest gate setup-producers --language csharp  # ends with: csharp: ready
```

## 2. Describe the project

Save this as `dytest.profile.json` in the project's root. Replace `Tests/Tests.csproj` with your test project,
`Tests` with its folder, `OWNER/REPO` with the repository, and `Source/Price.cs` with the file to start with.
`shop.price` is a feature name you make up; its parent `shop` is the project.

```json
{
  "schema": "dytest.profile/v1",
  "project": {"id": "shop", "repository": "OWNER/REPO", "root": "."},
  "registry": [
    {"id": "shop", "parent": null, "symbol": "Shop"},
    {"id": "shop.price", "parent": "shop", "symbol": "ShopPrice"}
  ],
  "routes": [{
    "id": "dotnet", "adapter": "dotnet-xunit", "stack_group": "dotnet",
    "command": {"argv": ["dotnet", "test", "Tests/Tests.csproj", "--no-build"], "cwd": ".", "timeout_s": 900},
    "test_roots": ["Tests"], "config_path": "Tests/Tests.csproj", "prerequisites": ["dotnet"], "tier": "light"
  }],
  "prerequisites": [{
    "tool": "dotnet", "version_constraint": "10.0.x",
    "check": {"argv": ["dotnet", "--list-sdks"], "cwd": ".", "timeout_s": 30},
    "install_instruction": "Install the .NET 10 SDK, then build the test project."
  }],
  "evidence": {
    "results_dir": ".dytest/results", "history_dir": ".dytest/history",
    "cache_dir": ".dytest/cache", "scratch_dir": ".dytest/scratch",
    "namespace": "project/host", "scratch_ownership": "run-attempt-marker"
  },
  "ripple": {
    "enabled": false, "list_path": null, "fallback": "disabled", "max_cache_age_s": null,
    "policy": {"status": "unselected", "admission_window": null, "silence_window": null,
      "runtime_budget_s": null, "admission_batch_limit": null}
  },
  "gate": {
    "enabled": true,
    "sources": [{"pattern": "Source/Price.cs", "owners": ["shop.price"]}],
    "producers": {
      "csharp": {"argv": ["dotnet", "{producers}/csharp/out/Dytest.GateProducer.dll", "{request}", "{response}"],
                 "cwd": ".", "timeout_s": 120}
    }
  }
}
```

Add `/.dytest/`, `bin/` and `obj/` to `.gitignore`.

## 3. Say which tests own the file

```bash
dytest template xunit-tags > Tests/DytestTags.cs
```

Then tag each test of that file with its feature, its level and what it guards:

```csharp
using Dytest.TestTags;

[Fact, Feature("shop.price"), IntegrationTest(typeof(Price)), Contract("a discount never makes a price negative")]
public void ADiscount_StopsAtZero() { /* ... */ }
```

DYTEST runs only tests that name a feature. When a PR changes listed source, every test in the test files it changes
needs these tags, and a ticket id in a tag is refused.

## 4. Check it

Commit, then:

```bash
dotnet build Tests/Tests.csproj
dydo test --feature shop.price                 # exit 0, "status": "passed"
```

Merge this first PR as usual. It is "not covered", because it changes no listed source.

## 5. Merge a covered change

From now on, a PR that changes `Source/Price.cs` needs a green on the tree that lands. `dydo merge` refuses without
one and prints these steps with the real commits filled in. In a clean checkout:

```bash
git switch --detach <target tip>
git merge --no-ff --no-edit <PR head>
dotnet build Tests/Tests.csproj
dydo test gate --base <target tip> --feature shop.price   # "Gate passed: ..."
dydo merge <PR> --match-head-commit <PR head> --match-base-commit <target tip>
```

Run the last command in the same folder. A green counts for that folder, that tree and that target only.

## When it says no

| You see | Do this |
| --- | --- |
| `Gate evidence-missing: ... no current changed maintained source modules` | The branch changes no listed source, so there is nothing to gate. Merge as usual. |
| `Gate evidence-missing: ... exact-tree evidence missing` | Commit or remove your changes; DYTEST judges only a clean tree. |
| `Gate test-failed` naming a test and a missing tag | Add the tag it names. |
| `run dytest gate setup-producers` | Run it; it is needed again after each DYTEST install. |
| `... the producer cannot measure` | Rewrite the member it names, usually a lambda in a property's initializer: name a method instead. |

To cover more, add patterns to `gate.sources` and tag their tests. To stop covering a file, remove its pattern in a
PR of its own.

---

## Related

- [What dydo merge asks DYTEST](../reference/dydo-merge-dytest.md)
- [`dydo test`](../reference/dydo-commands-utilities.md#dydo-test)
- [Testing Strategy](./testing-strategy.md)
