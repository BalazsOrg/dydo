# Speed budget for dydo's lint rules

[DR 075 §3](../../dydo/project/decisions/075-what-dydo-ships-stack-records-lint-packages-and-hooks.md):
measured on dydo, `DYDA001` costs no more than the median StyleCop rule enabled there under
`dotnet build -p:ReportAnalyzer=true`, and `dydo/comment-forms` costs no more than the median rule of
a pinned core set under ESLint's `TIMING`. CI fails above either budget. Both checks run in the
`lint-packages` job.

| Check | Command | Exit |
|---|---|---|
| ESLint rule | `node lint/budget/eslint-budget.mjs` | 0 within budget, 1 over it, 2 the run itself failed |
| C# analyzer | `node lint/budget/analyzer-budget.mjs` | 0 within budget, 1 over it, 2 a build failed |
| The checks' own tests | `node --test lint/budget/test/` | 0 green |

## Noise

Both checks repeat the measurement (ESLint 11 runs, C# 5 runs). Each run yields one ratio: the
rule's time over the median of its baseline, both taken from the same process at the same moment,
so a slow or busy runner scales both sides alike. The verdict is the median of those ratios, so
one disturbed run neither fails nor passes the check. There is no tolerance margin: a median ratio
above 1 fails, because a margin would hide a real breach.

## ESLint: `dydo/comment-forms` against a core set

The run uses its own [config](eslint.config.mjs) and the plugin's devDependencies. It does not
adopt ESLint as dydo's lint: there is no repository `eslint.config.*`, and DYD-2086 owns that
adoption. `TIMING=all` prints every rule, `--concurrency off` keeps the timing in one process.

**Fixture.** Every JavaScript file dydo owns outside `lint/` and the TypeScript viewer, named as
globs in [eslint-budget.mjs](eslint-budget.mjs): `npm/`, `setup-skills.mjs`, `statechart/`,
`claims/`, `tools/`, `skills/` and `DynaDocs.Tests/coverage/`. The check fails if ESLint lints no
file or cannot parse one.

**Core set.** Twelve core rules in everyday use, each doing per-file work of the kind a comment
rule competes with. Seven are in ESLint's recommended set.

| Rule | Work | Recommended |
|---|---|---|
| `no-unused-vars` | scope analysis | yes |
| `no-redeclare` | scope analysis | yes |
| `no-shadow` | scope analysis | |
| `prefer-const` | scope analysis | |
| `no-use-before-define` | scope analysis | |
| `no-unreachable` | code-path analysis | yes |
| `consistent-return` | code-path analysis | |
| `array-callback-return` | code-path analysis | |
| `no-fallthrough` | code paths and comments | yes |
| `curly` | token stream | |
| `no-unexpected-multiline` | token stream | yes |
| `no-useless-escape` | string and regex literals | yes |

Left out as trivially cheap: rules that test one node type and return, such as `no-debugger`,
`no-empty` or `eqeqeq`; their median is close to zero on any code. Left out as pathological: rules
that dominate every table, such as `no-useless-assignment` (its own dataflow pass) and the naming
and declaration style rules `camelcase`, `id-length` and `one-var`.

For another project, `--config <its config with the plugin added> --baseline table` compares the
rule with the median rule of that project's own `TIMING` table instead.

## C#: `DYDA001` against the enabled StyleCop analyzers

The check builds dydo's four consuming projects (`DynaDocs`, `DynaDocs.Tests`,
`Dydo.Analyzers.Tests`, `GateMetrics`) once normally, then rebuilds each one per run with:

- `-p:ReportAnalyzer=true`, for the per-analyzer times in the detailed build log;
- `-p:DydoCommentFenceLifted=true`, which lifts the branch fence in `Directory.Build.props`. With
  the fence on, `NoWarn DYDA001` suppresses every diagnostic the analyzer has, so the compiler
  never runs it and reports `<0.001` s;
- [dyda001-warning.ruleset](dyda001-warning.ruleset) and `WarningsNotAsErrors=DYDA001`, so dydo's
  unpurged comments report as warnings and the build completes. At Info the analyzer would not
  run, because the command-line compiler skips an analyzer whose diagnostics are all Info;
- `-p:ErrorLog`, whose SARIF names each rule's category and default state.

The baseline is every StyleCop analyzer with at least one rule enabled in the build. Roslyn runs a
StyleCop analyzer even when its category is configured off, so a rule's state comes from the
configuration the compiler received (the `/analyzerconfig:` files and `/nowarn:` on its command
line), resolved for each source file as Roslyn does: the rule's id, then its category, then all
analyzers, with `.editorconfig` before global config and the nearest file winning. On dydo that is
SA1402 alone. Times are summed over the four projects; a `<0.001` entry counts as 0.0005 s.
