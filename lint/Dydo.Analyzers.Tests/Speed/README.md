# DYDA001 speed test

`SpeedBudgetTests` is DYD-1609 acceptance 8 for the C# analyzer, as ruled on DYD-2473: one test in
the normal analyzer suite, so `dotnet test` runs it like any other. DYDA001 fails it when it costs
more than twice the median of a few ordinary StyleCop analyzers, measured in the same process and
run on the same fixture. Adopters run no timing check.

## Fixture

[Fixture](Fixture) holds ten files from dydo's `Services/`: 3,401 lines. They are stored as
`.cs.txt`, so no project compiles them and no tool scans them as source.

- `ShellReader.cs`, `PrCallScanner.cs`, `PrCallScanner.MergeRoutes.cs`, `SafeDeleteService.cs`,
  `OffLimitsService.cs`, `CommandPosition.cs`, `GuardLift.cs`, `ConfigService.cs`,
  `DydoInvocationScanner.cs` and `WorktreeCleaner.cs`.
- Each file had every comment DYDA001 reports deleted, repeated until none was left. This is the
  simulated DYD-2086 purge: the code is the state an adopter stays in once it passes the rule.
- The test compiles the files as a packable project, as DynaDocs is. So the doc comments that pass
  on public members stay and take the published-surface path, which binds symbols.
- The compilation references the runtime's own assemblies only. Types from the rest of dydo do not
  resolve; each analyzer still sees every syntax tree and its semantic model.
- The test asserts DYDA001 reports nothing on it, so the fixture cannot drift out of passing.

To rebuild it from newer sources, run DYDA001 in packable mode over the same files, delete each
reported comment (whole lines when the line holds nothing else), and repeat until none is reported.

## Reference analyzers

Eight StyleCop analyzers, from the `StyleCop.Analyzers` package dydo's build already pins. Each one
reads every comment or every line of a file, so it does the same job as a comment rule:

| Analyzer | Work |
|---|---|
| SA1004 DocumentationLinesMustBeginWithSingleSpace | every doc comment line |
| SA1005 SingleLineCommentsMustBeginWithSingleSpace | every `//` comment |
| SA1028 CodeMustNotContainTrailingWhitespace | every line's trailing trivia |
| SA1120 CommentsMustContainText | every comment |
| SA1512 SingleLineCommentsMustNotBeFollowedByBlankLine | every `//` comment and the line after it |
| SA1515 SingleLineCommentMustBePrecededByBlankLine | every `//` comment and the line before it |
| SA1600 ElementsMustBeDocumented | every member's doc comment and accessibility |
| SA1629 DocumentationTextMustEndWithAPeriod | every doc comment's text |

Left out:

- **Trivial analyzers.** These test one node kind and return, such as SA1124 (regions) or SA1302
  (interface names). On this fixture 66 of StyleCop's 188 analyzers take under 0.1 ms. Their
  median is close to zero on any code.
- **Pathological analyzers.** SA1101 (`this.` prefixes) binds every identifier and takes 72 ms,
  more than all the others together.

On a probe of all 188 analyzers, DYDA001 took 1.1 ms, mid-table. The eight above took 1.3–6.1 ms.

## Method

1. Parse the fixture once, then build a fresh compilation for each run.
2. Run DYDA001 and the eight references together through `CompilationWithAnalyzers`, with
   `concurrentAnalysis: false` and `logAnalyzerExecutionTime: true`. Read each analyzer's
   `ExecutionTime` from `GetAnalyzerTelemetryInfoAsync`.
3. Discard 3 warm-up runs, which pay JIT and first-touch costs. Then measure 11 runs, with a full GC
   before each so that a collection does not land inside one analyzer's callbacks.
4. Each run gives one ratio: DYDA001's time over the median reference time from that same run.
5. The verdict is the median of the 11 ratios, and it fails above 2.

Why it holds on a shared, loaded host:

- The analyzers run sequentially on one thread, in one process, over the same trees, interleaved
  tree by tree. Host load or a slow runner stretches every analyzer in the run alike, and the ratio
  cancels it.
- A burst that hits one side of one run moves one ratio. The median of 11 ignores up to 5 of them.
- The test runs in its own xunit collection with parallelization off, so the suite's other tests
  do not share its process while it measures.
- The test project sets `TieredCompilation` to `false`, so every analyzer runs fully optimized code
  from the first call. With tiering on, an analyzer's hot methods moved to the optimized tier at
  different moments in different processes. Run medians then split into two clusters (0.05–0.13
  and 0.24–0.27 on the real rule), and one red run jumped from 4.5 to 11 partway through. With
  tiering off, twelve green runs fell within 0.17–0.28 and five red runs within 6.0–6.6.
- There is no sleep or timeout. Only the ratio is asserted, never an absolute time.

The test writes every ratio to its output, which `dotnet test --logger "console;verbosity=detailed"`
prints.
