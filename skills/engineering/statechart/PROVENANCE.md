# Statechart provenance

Source: [cursor/plugins, pstack/skills/statechart](https://github.com/cursor/plugins/tree/eb55343ae3a4756eb49fee9367d1e870992414b4/pstack/skills/statechart),
commit `eb55343ae3a4756eb49fee9367d1e870992414b4`. This is the canonical source,
not the generated Claude harness copy. [LICENSE](LICENSE) is the pinned pstack MIT
license, Copyright (c) 2026 Lauren Tan.

The compiler, frontends, passes, backends, corpus and renderer guide are vendored.
Not vendored: upstream's Lean 4 proof mode (`4d5593ed`, #1366): `scripts/lean/`, the
`lean-*` tests and corpus, the `.lean` branch of `statechart.ts` and `worker.ts`, its
`pipeline.test.ts` cases, its SKILL.md sections and its render classes. The skill runs
through `dydo statechart`, whose runtime checks TLA+ only. Also not vendored: upstream's
Node `janitor.ts` (`0b46ec39`), which replaces `/bin/sh` for native Windows; here Windows
cleanup runs in the Job Object janitor below, and POSIX keeps the shell janitor.

Local changes:

- Both hosts allow implicit invocation: the Codex metadata sets it, and upstream's
  Claude `disable-model-invocation` gate is removed. The description names both uses,
  the agent check and the walkthrough. Formal-check use retains the model, config,
  bounds and sync commit.
- SKILL.md keeps the "Two uses" section, runs through `dydo statechart` and its
  approval flow, and shows a chart and hands off charts only in a walkthrough or when
  asked. It explains what a capped rerun leaves unchecked. Both SKILL.md and
  `references/render.md` point to the SVG dydo renders and use "reader" for upstream's "operator".
- Folder-local Git attributes retain LF for executable shell scripts and the
  byte-compared corpus even when the host enables `core.autocrlf`.
- A native PowerShell launcher selects supported Node. Windows workers wait until
  a Job Object owns them; the job kills their descendants on exit. A detached Node
  janitor cleans task-owned scratch after normal or abrupt parent termination.
  POSIX launch and process groups retain the pre-`0b46ec39` shell janitor; the
  supervisor kills the group through upstream's `kill.ts`.
- Streamed TLC/DOT lines normalize CRLF: `linesOf` also strips a trailing `\r` from
  each line of an iterable, which upstream's `splitLines` leaves as given. Tool overrides resolve against the caller
  before TLC changes directory (upstream issue #973 / PR #1017). Empty output folders
  on Windows use non-recursive rmdir before rename; existing content is never removed.
- `exitClass` has an explicit literal return type. Two upstream async test callbacks
  discard their return values for the pinned local TypeScript check. Neither changes assertions.
- `tsconfig.json` adds `noUnusedLocals` and `noUnusedParameters`, which dydo's static gate
  checks with strict types; the unused bindings upstream left in byte-identical files stay.
  `worker.ts` and `native-entry.ts` write each part through `Buffer.from`, the same bytes as
  upstream's string-only conversion, without the arm no compiled part reaches.
- The region check builds the possible starts and joint moves one at a time and stops at
  the first one the model lacks; upstream builds the whole product first. The loop check
  compares an exit's label and whole destination with the steps of the loop's own states;
  upstream compares each region alone. `test/regions.test.ts` covers both.
- `passes/step-notes.ts` and `passes/path-evidence.ts`, called from `pipeline.ts`, make the
  report's sentences from what was observed and leave upstream's `label.ts`, `mermaid.ts`
  and `report.ts` whole. A step's note names every change it was seen to make: regions
  together, one alone, none. On a chart of bug paths the notes speak of these paths, the
  legend says "in at least one case" where no state behind the mark is known to pass, and
  the report says when a state may break a rule that the chart does not mark there. Seven
  recorded reports (`LoginGuarded`, `LoginParallel`, `MediaPlayer`, `MediaPlayerFixed`,
  `MediaPlayerProps`, `TwoPhase`, `TwoPhaseFixed`) changed in their step notes only.
  `test/wording.test.ts` covers both.
- `passes/scope.ts`, called from `pipeline.ts`, says below the report's counts when the config
  named no rule, so nothing or only a deadlock was checked. The command repeats it as its
  last line. `test/scope.test.ts` covers both.
- CLI output validation, worker launch and publication are local functions
  to meet the cognitive-complexity limit; verdict classification avoids a nested ternary.
  Native lifecycle tests retain real tool execution with absolute, relative, bare and
  unset `JAVA`, and controlled failure tests cover ownership and cleanup errors.
- Windows tool launches and recurring test subprocesses request hidden consoles,
  including Java discovery, real TLC and idle lifecycle fixtures. The job guard starts
  PowerShell by its full path, so no file in the caller's folder takes its place;
  `kill.ts`, which names `taskkill` alone, is reached on POSIX only.
  Job ownership, handshakes, termination and cleanup remain intact.
- Tests serialize files, normalize plain TLC line endings, and explicitly skip the
  upstream POSIX CLI/recording harness on Windows. All original cases remain for POSIX.
  Native Gherkin acceptance and Windows lifecycle tests are added, alongside the CRLF
  regression. Skips are not Windows proof. In `test/cli.test.ts` the only local lines are
  that skip wrapper, the pinned replay jar, `exitClass` from `test/tlc.ts` and the two
  discarded callback returns; dydo's POSIX janitor tests are in `test/posix-janitor.test.ts`.
- The renderer tests install nothing while they run. Upstream's `before` hook runs
  `npm install` for Pele 1.9.0, Mermaid 11.16.0 and jsdom 26.1.0. Here Pele is the
  managed module that `STATECHART_PELE` names. Mermaid and jsdom are dev dependencies,
  locked with fast-check in `scripts/pnpm-lock.yaml` and restored by
  `pnpm install --frozen-lockfile`, which runs no dependency build scripts. Without
  either, the renderer cases skip by name. Their cases and assertions are upstream's.
- dydo's native invocation enters through `native-entry.ts`. On Linux,
  `posix-lifetime.ts` checks inside the control channel and process group that dydo's
  native owner hands over; that owner performs scratch cleanup.
- Checker input must be the official TLC 1.7.4 jar by SHA-256. A `CommunityModules.jar`
  beside it is rejected as an unpinned dependency, and each run copies only the verified
  jar into owned scratch. Replay tests therefore need the real jar in `TLA2TOOLS` and
  skip without it. The config-fuzz oracle runs in Java's source-file mode and skips on
  a Java without a compiler, such as the managed JRE.
- Original Balazs Bodnar MIT Java sources under `scripts/java/` route TLC through a
  loopback RMI socket bootstrap; SANY stays direct. TLC calls require the sealed helper
  and never fall back to raw TLC, whose listener would otherwise bind every interface;
  see [its readme](scripts/java/readme.md).

The Windows-era review and build records are at
[67cd2127](https://github.com/bodnarbalazs/dydo/tree/67cd21278872679398479601b99d95125678b7cd/dydo/project/pitfalls/dyd-415-statechart-evidence).

Dependencies and setup: [runtime](references/runtime.md). The original package test
script is `node --disable-warning=ExperimentalWarning --test test/*.test.ts`;
the local command adds `--test-concurrency=1` to protect a shared machine. Runtime
TLC still uses its upstream pinned one worker, fingerprint 0 and final liveness check.

## Upstream TypeScript blobs

Each upstream TypeScript file under `scripts/` at the pin, except the Lean 4 files
under `scripts/lean/` and `scripts/test/lean-*`, with its Git blob hash as
`git ls-tree` prints it. dydo's assurance gates measure a local TypeScript file whose
blob hash differs from its line here, or that has no line. A byte-identical file stays
vendored upstream code. Change this list only when the pin moves.

```upstream-blobs
dec8b2f6671f2d110cd880f7af8d2c714cdf23a3  scripts/backends/cfg.ts
21ad39cb1efe72e4507df5c7599f32596612545f  scripts/backends/mermaid.ts
1ece33e8c45995493e84bc948ad613fce15481ab  scripts/backends/plain-text.ts
62e2a853375a1141491ef54fed8fd0d81a1bcd3c  scripts/backends/report.ts
4f6ade5a9a74c8e74a58125dc7a5d035ea2ca36b  scripts/frontends/config.ts
09d5481e70d9cf911dc16ddf655c91c197ff1fac  scripts/frontends/dot.ts
9b1eda59f12861b8fb981d6046741417cd1be667  scripts/frontends/marks.ts
e835b065e775a1b822eede5b1515d0401ce8356b  scripts/frontends/messages.ts
3fbe34f1a6b344c56cfd5afba3b90fe9a397c405  scripts/frontends/spec.ts
43387c12b314c343d7a046de2fd095a3950b0026  scripts/frontends/trace.ts
d73ddec9ee3fa6077c644625002707a96d0938a1  scripts/frontends/value.ts
4f2ddd925332773b68918c40e62fc79a3a32571b  scripts/frontends/verdict.ts
ed8a1b5f9f0b4104a901a966bdfd66f13102d5ce  scripts/frontends/view.ts
80fd403fe3c231b0986f239ba8c74a60b52c05f7  scripts/ir.ts
5e69fb316c9e6bd4bc1de68781b43c345381188b  scripts/janitor.ts
014d7c35049a8786359264cb4489c0c5e0a7ff1d  scripts/kill.ts
7d95d4fb57311c26bbbaca42eb283421f56140e0  scripts/passes/annotate.ts
cc8c197726137a0875462702e39cd07cbf55d547  scripts/passes/label.ts
15db7deda016faee9c0da33c2c419be51e528ed6  scripts/passes/lift.ts
7e5a3825adde46e8a625ad9e167cb0ce6b712174  scripts/passes/loop-check.ts
632a5c4ae6d6101c89f46803605c09b6a96f9b6f  scripts/passes/paths.ts
d5b6a521dc970f888d615d41caf692d0f7bcb2ec  scripts/passes/reach.ts
ae499230f5ba441d704386bd24df73cad3c92af7  scripts/passes/region-check.ts
bb7aea062410be42c25c779ca748c2b52c3e5a82  scripts/passes/regions.ts
f12a2e07f6e4fe283cfd1b2fc0d3f83dd3d75758  scripts/pipeline.ts
45e13dcb4d4ee41d4437ed64e3177fe1a412ae56  scripts/run.ts
7ca45e769b782fb0022feca4935d59d0a9768826  scripts/statechart.ts
95ba9e86ba3f40fbe30b0a926f43bef082137af3  scripts/test/chart.test.ts
ee80722d6fdbb1e3c091c0c9f6f981636f61a264  scripts/test/cli.test.ts
88ec2d3d0b09cd85759507aaf786722add1a2cb7  scripts/test/config-fuzz.test.ts
90a4104e9b24d3f6144fae69a8ac42ea5251299b  scripts/test/corpus.test.ts
c6aff9cadcc724202d7308a93fe2e17cc9aa64f4  scripts/test/differential.test.ts
1290403c9f1a30f8832f8fbf2635482486ffb8f9  scripts/test/drawn.ts
b6634ad7ac998851cbce400bf5a52b37ee96ea80  scripts/test/java.ts
82497246cf25f2f11892c1ecca2a7a33cf36ef75  scripts/test/labels.ts
4e0d3c358809a2c3b17a171b3e4601f3f2790992  scripts/test/messages.test.ts
01a76e3b39c9d29e86198a45bbf370290b523631  scripts/test/pipeline.test.ts
434e25612db133034c5a9f7e04965906488ef01c  scripts/test/plain-tlc.test.ts
57ff41e926875b65a455e0694c743a5c3562c4d5  scripts/test/render.test.ts
7f27d04ee195e05d0ccea6c9e024a7b2890fde45  scripts/test/tlc-out.test.ts
f659423d24c489616168096695ecfde1714bf45d  scripts/test/tlc.ts
1d5a1a66ae7080f9ebf81b0f84718c654f4b6061  scripts/worker.ts
```

## Upstream delta check, 2026-12-11

Four upstream commits touch the path after the previous pin
`1ba91fc25c0977741dd0e267849e6234b037ed0a`, and `eb55343a` is its latest; upstream main
at `69cc6836c79e0fe9ec02748f638d76b2caf0f554` adds none after it.

- `bf0c7cd8` (#1236), chart and label fixes with their tests: adopted.
- `0b46ec39` (#1292), native Windows and `\r\n` line ends: adopted, except `janitor.ts`
  as above. The split on `\r?\n`, UTF-8 TLC output and hidden windows join the local
  Windows support.
- `4d5593ed` (#1366), Lean 4 proof compilation: not vendored, as above.
- `eb55343a` (#1389), tighter SKILL.md and render prose: adopted for TLA+.

The license is unchanged. Upstream issues and pull requests were not rechecked in this
sync; the 2026-10-29 check is in this file's Git history.
