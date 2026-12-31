---
area: guides
type: guide
---

# Turn on DYTEST

DYTEST runs a project's tests and remembers which tree they passed on. Once it is on, `dydo merge` lands a change to
the source you list only when DYTEST is green for the tree that lands. A project that never turns it on merges as
before, with a note that nothing was covered.

This page takes a .NET project with xUnit tests, on Linux, from nothing to its first covered merge. Start small: one
source file and its tests. A PR that changes nothing you list stays "not covered"; one that does has every source file
it changes judged, listed or not. For Python and TypeScript, use the routes in DYTEST's own `docs/install.md`.

## 1. Install it, once per machine

You need Git, pipx, Python 3.13 or later and the .NET 10 SDK. The DYTEST repository is private, so Git needs access
to it.

```bash
pipx install --force 'git+https://github.com/BalazsOrg/dytest.git@v0.2.0'
dytest --version                               # dytest 0.2.0
dytest gate setup-producers --language csharp  # prints: csharp: ready
```

## 2. Describe the project

Work on a branch of its own; it becomes your first pull request. Save this as `dytest.profile.json` in the project's
root, and replace:

- `Tests/Tests.csproj` with your test project, and `Tests` with its folder;
- `OWNER/REPO` with the repository, and `Source/Price.cs` with the file to start with;
- `shop` with a short name for the project, and `shop.price` with a name you make up for the feature that file
  belongs to. `symbol` is the same name written as one word.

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

If your project enforces [one top-level type per file](../reference/stacks/dotnet.md), split
`DytestTags.cs` into eight files, one per attribute class. Keep `namespace Dytest.TestTags;` in each.

The tags need `<ImplicitUsings>enable</ImplicitUsings>`, which `dotnet new xunit` sets.
Tag each test of that source file with its feature, one level and at least one job:

```csharp
using Dytest.TestTags;

[Fact, Feature("shop.price"), IntegrationTest(typeof(Price)), Contract("a discount never makes a price negative")]
public void ADiscount_StopsAtZero() { /* ... */ }
```

| Tag | Pick |
| --- | --- |
| Feature | the id from the profile's `registry` |
| Level, exactly one | `EndToEndTest`, `IntegrationTest(typeof(...))` with the class the test calls, or `UnitTest(needs: "...", notBuilt: "...")` |
| Job, at least one | `Contract("...")`, `Trap("...")`, `Edge("...")` or `Pin("...", until: "...")`, in words, without a ticket id |

When a PR changes listed source, the gate refuses a test without a level or a job in the test files it changes.

**It does not refuse a missing `Feature`.** DYTEST 0.2.0 never runs such a test and still says `Gate passed`, even when
the test would fail. Check that the number after `Gate passed:` is the number of tests you expect, and keep running
the whole suite in your CI.

## 4. Check it

Commit, then:

```bash
dotnet build Tests/Tests.csproj
dydo test --feature shop.price                 # exit 0, "passed: 2 passed, 0 failed, 0 unknown"
```

Merge this first PR as usual. It is "not covered", because it changes no listed source.

## 5. Merge a covered change

From now on, a PR that changes `Source/Price.cs` needs a green on the tree that lands. `dydo merge` refuses without
one and prints these steps with the real commits filled in. They build and run the PR's code as you, so take only a PR
whose code somebody has read. In a clean checkout:

```bash
git switch --detach <target tip>
git merge --no-ff --no-edit <PR head>
dotnet build Tests/Tests.csproj
dydo test gate --base <target tip> --feature shop.price   # "Gate passed: ..."
dydo merge <PR> --match-head-commit <PR head> --match-base-commit <target tip>
```

Run the last command in the same folder. A green counts for that folder, that tree and that target only.

After `Gate passed` come lines such as `Coverage report: ...`, `missing module coverage` and `Statics gap ...`. They
only inform, and no coverage package is needed.

## When it says no

| You see | Do this |
| --- | --- |
| `Gate evidence-missing: ... no current changed maintained source modules` | The branch changes no listed source, so there is nothing to gate. Merge as usual. |
| `Gate evidence-missing: ... exact-tree evidence missing` | DYTEST judges only a clean tree. Remove your changes, or commit them on the PR's branch and start step 5 again. |
| the same, and `git status` shows nothing | The project tracks a symbolic link or a submodule, and DYTEST 0.2.0 gives such a project no green. Replace the link by a file, or turn the gate off until DYTEST can. |
| `missing declared ... producer tooling` | The PR also changes a file in a language your profile names no producer for. Put that file in a PR of its own, or add its producer. |
| `cognitive complexity above 20` | It names the method. Make it simpler. If the file is not one you list, you can put it in a PR of its own instead. |
| `Gate test-failed` with `no level` or `no job` | Add the tag to the test it names, on the PR's branch. Check its `Feature` too. |
| `Gate test-failed` with `selected native tests failed` | A test failed. The gate does not say which: run `dotnet test Tests/Tests.csproj` to see it. |
| `run dytest gate setup-producers` | Run it; it is needed again after each DYTEST install. |
| `Gate evidence-missing` with more tests run than passed, and none failed | A test was skipped, and DYTEST takes a skip for missing evidence. Give platform-specific tests a feature with `parent: null` outside the portable gate family. Run it on its own system. Keep the tests in `--full` and record the skips elsewhere. |
| `execution identity absent from plan` naming a test | The test's name holds an emoji or a line separator, usually from its `InlineData`. Write it another way there. |
| `... the producer cannot measure` | Rewrite the member it names, usually a lambda in a property's initializer: name a method instead. |

To cover more, add patterns to `gate.sources` and tag their tests. To stop covering a file, remove its pattern in a
PR of its own.

## Before you try mutation testing

DYTEST can also change your code on purpose and see whether a test notices (`dydo test --mutate`). `dydo merge` never asks
for it. **Such a run executes your code with faults in it, as you,** and DYTEST 0.2.0 keeps it from the network alone. One
of dydo's own runs opened a text editor on the desktop: a fault made .NET open a file instead of running it. A fault in
code that deletes files or ends processes can do just that. So:

- try it on code that is harmless when it goes wrong;
- put stand-ins for `xdg-open`, `gnome-open`, `gio` and `kfmclient` that only fail first on `PATH`, and unset `DISPLAY`,
  `WAYLAND_DISPLAY` and `DBUS_SESSION_BUS_ADDRESS`. That keeps such a file closed. It does not protect your files.

---

## Related

- [What dydo merge asks DYTEST](../reference/dydo-merge-dytest.md)
- [`dydo test`](../reference/dydo-commands-utilities.md)
- [Testing Strategy](./testing-strategy.md)
