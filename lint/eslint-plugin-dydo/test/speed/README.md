# dydo/comment-forms speed test

[speed.test.mjs](../speed.test.mjs) is DYD-1609 acceptance 8 for the ESLint rule, as ruled on
DYD-2473: one test in the plugin's normal suite, which `node DynaDocs.Tests/coverage/node_tests.cjs` runs.
`dydo/comment-forms` fails it when it costs more than twice the median of a set of ESLint core
rules, measured in the same process and run on the same fixture. Adopters run no timing check.

## Fixture

[fixture](fixture) holds 40 files and 3,295 lines from dydo. They are stored as `.txt`, so neither
`node --test` nor any linter picks them up; the test lints each under its name without `.txt`.

- **TypeScript and TSX:** the viewer's `src/`, without its `*.test.*` files.
- **ES modules:** `statechart/captain/*.mjs`.
- **Browser scripts:** `tools/skill-canvas/page/render.js` and `graph.js`.

How it was made:

- Every comment the rule reports was deleted, repeated until none was left. This is the simulated
  DYD-2086 purge: the code is the state an adopter stays in once it passes the rule.
- [fixture/package.json](fixture/package.json) lists every fixture file in `exports`, as a
  published package does. So the 42 JSDoc comments that pass on exported declarations stay. They
  take the rule's published-surface path: the declaration lookup and the package manifest.
- Without them the fixture would hold no comment at all, and only the rule's per-file work would be
  measured.
- The test asserts the rule reports nothing and no file fails to parse.

## Reference rules

These are the twelve core rules the earlier DR 075 §3 budget used. Each does per-file work of the
kind a comment rule competes with, and seven are in ESLint's recommended set.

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

Left out:

- **Trivially cheap rules,** which test one node type and return, such as `no-debugger`,
  `no-empty` or `eqeqeq`. Their median is close to zero on any code.
- **Pathological rules,** which dominate every table, such as `no-useless-assignment` (its own
  dataflow pass) and the naming and declaration style rules `camelcase`, `id-length` and `one-var`.

They run with default options:

- **Reports.** On the TypeScript files, `curly`, `no-use-before-define`, `no-unused-vars` and
  `prefer-const` report. The rules that set the median report nothing (`consistent-return` and
  `no-unreachable` on the last probe).
- **Parser.** The TypeScript files use `@typescript-eslint/parser`, from the locked
  packages of `DynaDocs.Tests/coverage`.

## Method

1. Lint the whole fixture in one `Linter`, with the comment rule and the twelve references all on,
   once per run.
2. Read each rule's time from ESLint's own `stats` option: `verifyAndFix` with `fix: false`, then
   `getTimes()`. This is the timer behind `eslint --stats` and `TIMING`. Sum each rule's time over
   the files.
3. Discard 3 warm-up runs, which pay JIT and first-touch costs. Then measure 15 runs.
4. Each run gives one ratio: the comment rule's time over the median reference time from that
   same run.
5. The verdict is the median of the 15 ratios, and it fails above 2.

Why it holds on a shared, loaded host:

- ESLint calls every rule's listeners in turn over one traversal of each file, in one process. Host
  load or a slow runner stretches every rule in the run alike, and the ratio cancels it.
- A burst that hits one side of one run moves one ratio. The median of 15 ignores up to 7 of them.
- There is no sleep or timeout. Only the ratio is asserted, never an absolute time.

The test prints every ratio as a test diagnostic (the `ℹ` line in the runner's output).
