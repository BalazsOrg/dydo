# Worked example: a red check on dydo's runner

This example runs in the dydo repository, on its own suite and runner. In another project, take the same three runs and use the commands its `dydo/guides/testing-strategy.md` names.

## The test

The 25 December run used xUnit traits. For new tests use [dydo's job tags](#dydos-job-tags).
`DynaDocs.Tests/Docs/CheckCommandTests.cs` drives `dydo check` through `DocsCase` and asserts the exit code and finding. Abridged:

```csharp
public sealed class CheckCommandTests
{
    [Theory]
    [Trait("Job", "contract: files-off-limits.md and dydo-commands-core.md dydo check (validates the off-limits file; literal paths must exist; a finding there is a warning)")]
    [InlineData(OffLimitsHead + "```\n.env*\n```\n", null)]
    // ... three more rows ...
    public void TheOffLimitsFile_IsValidated(string? offLimits, string? shown)
    {
        using var docs = new DocsCase();
        // writes offLimits, or deletes the file when it is null

        var (_, output) = docs.Expect(0, "check");

        // asserts that `shown` is reported, or that nothing is
    }

    [Fact]
    [Trait("Job", "trap: DYD-1580 an unclosed fence in the off-limits file silently dropped the patterns after it; check must fail with exit 1")]
    public void AnUnclosedFenceInTheOffLimitsFile_IsAnError()
    {
        using var docs = new DocsCase();
        docs.Write("files-off-limits.md", OffLimitsHead + "```\n.env*\n");

        var (_, output) = docs.Expect(1, "check");

        Assert.Contains("files-off-limits.md", output);
    }
}
```

`AnUnclosedFenceInTheOffLimitsFile_IsAnError` guards a trap: `dydo check` must report an unclosed fence as an error and exit 1, not as a warning with exit 0. The red check below measures exactly that, the severity and the exit code.

**Each tag sits on the test it describes.** xUnit adds a class's traits to every test in it. This trap was once a theory row under a class tagged `trap:`, and the tag was false for every other row. A tag must be true of every case it covers and name the failure its test catches.

## The runner

dydo's runner is the testing facade `DynaDocs.Tests/coverage/code_check.py`. `test --stack dotnet` runs the .NET suite in an isolated git worktree, with your uncommitted changes copied in, so a planted bug is tested without a commit. Arguments after `--` go to `dotnet test`; `--filter` selects the tests. The test row needs only the Python standard library, so the pinned interpreter or any CPython 3.14 runs it. Run it under the host's gate lock and memory cap, as testing-strategy's Runner prerequisites and shared hosts says.

```bash
python3.14 DynaDocs.Tests/coverage/code_check.py test --stack dotnet -- \
  --filter "FullyQualifiedName~DynaDocs.Tests.Docs.CheckCommandTests&FullyQualifiedName~OffLimitsFile"
```

Each run writes a `result.json` under `DynaDocs.Tests/coverage/results/` and prints its path. Exit 0 is a pass and exit 1 a measured failure.

## The three runs

Recorded on 2026-12-25, on the code of `9053f769bf34f523a4a8c5630f83cbf338e1a3d5`, with .NET SDK 10.0.303 and CPython 3.14.4.

**1. Green on the code as it is.**

```text
Passed!  - Failed:     0, Passed:     6, Skipped:     0, Total:     6, Duration: 578 ms - DynaDocs.Tests.dll (net10.0)
dotnet test: PASSED (child exit 0)
Aggregate: 0
```

**2. Red with the guarded code broken.** Plant the bug in `Rules/OffLimitsRule.cs`: every format issue becomes a warning.

```diff
-                issue.IsError ? ViolationSeverity.Error : ViolationSeverity.Warning
+                ViolationSeverity.Warning
```

The same command fails on the trap, for the reason it names: exit 0 where 1 was due.

```text
Failed DynaDocs.Tests.Docs.CheckCommandTests.AnUnclosedFenceInTheOffLimitsFile_IsAnError [18 ms]
  Error Message:
   dydo check: exit 0, expected 1
WARNINGS:
  dydo/files-off-limits.md
    - Unclosed code block (``` without closing ```)
Found 0 errors, 1 warnings in 2 files.
Failed!  - Failed:     1, Passed:     5, Skipped:     0, Total:     6, Duration: 840 ms - DynaDocs.Tests.dll (net10.0)
dotnet test: FAILED (child exit 1)
Aggregate: 1
```

The other five stay green: they guard other things. A test that stays green under every plausible break of its code can never fail, and that is a finding.

**3. Green again** after undoing the planted line by hand. Undo only your own plant: a `git checkout --` of the file would also throw away any other uncommitted edit in it.

```text
Passed!  - Failed:     0, Passed:     6, Skipped:     0, Total:     6, Duration: 183 ms - DynaDocs.Tests.dll (net10.0)
Aggregate: 0
```

On your ticket, record the command, the commit, the planted edit, and what each of the three runs printed.

## Many plants: a plant list

When a rebuild red-checks many tests, script the check. A plant is one exact source edit, old text to new text, and the tests it should turn red. A driver applies a plant, runs those tests through the facade, logs the result, and restores the file's original bytes. The guard-hook rebuild ran 46 plants this way in about 10 minutes of machine time. The list is also a record a reviewer can rerun.

## As a bug

Had the severity bug shipped, the same test is the reproduction: red as in run 2 before any fix. Fix the code and watch it go green. Then revert the fix once, watch the test fail again, and restore the fix.

## dydo's job tags

| Language | Tag |
|---|---|
| C# | Add `using Dytest.TestTags;`. On the test method, give the owning feature, exactly one level and at least one named job. Keep ticket IDs out of tag text. |
| Python | a `Job: <kind>: <cite>` line in the test's docstring |
| Gherkin | a `# Job:` comment heading the feature file |
| Node | the start of the test's name: `test('<kind>: <cite> \| <what it shows>', …)`. A loop puts it in the name of each test it registers |

The pass-through test in `DynaDocs.Tests/EndToEnd/TestPassThroughProcessTests.cs` uses these attributes.

```csharp
[Feature("dydo.test"), EndToEndTest, Contract("dydo test passes arguments, output and exit code through to dytest unchanged")]
```

## dydo's boundaries

- **In process**: `DydoCli.Run` and `DydoCli.RunCombined` run a command line through the registered command tree, the way `Program.cs` does, and capture the exit code and output. `DocsCase` gives the test a disposable docs project. Most boundary tests start here.
- **Out of process**: `DynaDocs.Tests/EndToEnd/` runs the built `dydo.dll` as a subprocess, for what in-process parsing cannot reach: startup, real exit codes, the guard hook.
