---
area: project
type: reference
---

# DYD-3532 - The shipped npm launcher tests

[DYD-3532](https://linear.app/bodnar-balazs/issue/DYD-3532) covers the npm part of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), approved in
[DYD-3318](https://linear.app/bodnar-balazs/issue/DYD-3318). This is the writer's evidence
for an independent review. The [worked method](./dyd-1734-guard-hook-rebuild.md) and
[DR 067](../decisions/067-what-tests-are-for.md) govern which rows stay.

## What changed

The clean base and pre-wipe commit was `dd38a63e2a886299ff5c64207d899882bed7fc05`.
After checking the launch paths for safe execution and timing the old suite, I removed the four
tracked files in one operation on the ticket branch. I staged their replacements together so the
Node runner always has a nonempty npm selection at a committed tip.

```sh
git rm -- npm/test/download.test.cjs npm/test/install.test.cjs npm/test/launcher.test.cjs npm/test/statechart.test.cjs
```

I wrote 14 cases from the package contract before the full trap pass. The tests now run
the postinstall command and the public `dydo` target declared by `npm/package.json` in
disposable package copies. Each test or registration loop has a `// Job:` tag.

- Installation in `npm/README.md` and the five assets in `.github/workflows/release.yml`
  determine the supported release requests. Each simulated platform receives the real archive
  format. The tests check the requested version and asset, redirects, extracted bytes, cleanup,
  version marker and executable access for POSIX packages on Linux. A current install works
  offline. Missing binaries, failed upgrades and unsupported hosts exercise separate recovery paths.
- [DYD-105](https://linear.app/bodnar-balazs/issue/DYD-105) preserves arguments, standard
  streams, exit status and the synchronous Windows spawn exception. The stand-in native command
  runs under Node. It echoes the actual arguments and hook input and returns a controlled status.
- [DR 062](../decisions/062-statechart-invocation-manages-prerequisites.md) and
  [DYD-415](https://linear.app/bodnar-balazs/issue/DYD-415) require the statechart handoff.
  The plan passes through with exit 3, the hidden child gets the caller's environment and a
  private lifetime pipe, and a pipe error cannot mask the plan. On resume the fixture prints
  the lifetime flag and saved request arguments. After that readiness line the test kills its
  own shim and waits for EOF from the native stand-in while the caller kept stdin open.
  The native owner consumes the flag in `Program.cs` and `StatechartOuterLifetime.cs`.

## Trap pass and cuts

I read all four old files with `git show dd38a63e2a886299ff5c64207d899882bed7fc05:npm/test/<file>`.
The numbers below refer to TAP discovery order within the full four-file command below.

| Old rows | Disposition in the new suite |
|---|---|
| 1–2, redirect and 404 | Release rows 1–5 consume a 301 then a 302. Row 10 checks the 404, recovery URL, alternative installer and absence of an archive. |
| 3–4, disk full, loop and network error | Ported as 9, 7 and 8. The failed stream writes a real prefix. The loop fixture eventually returns 404 so a missing limit cannot run away. The connection error arrives before a response. |
| 5–7, tar, ZIP and binary download | Rows 1–5 extract through postinstall. Kept the fixed ZIP containing `dydo.exe` because GNU tar cannot create it. Dropped the internal return-path assertion. |
| 8–11, unsupported, cached, successful and failed installs | Rows 12, 6, 1–5 and 10–11 observe exits, diagnostics and disk state. Removed module overrides, call logs and the incidental cache-hit wording. |
| 12 and 15, unsupported or absent binary | Rows 12 and 15 use the actual bin command. The second missing-binary check duplicated the same failure. |
| 13, child events | Ported async EACCES and SIGTERM as 17–18. Rows 13–14 cover ordinary exits. Node reports a code or a signal on exit, so the synthetic pair of nulls has no separate case. |
| 14, platform and path helpers | Rows 1–6 and 10–12 exercise real paths, marker whitespace, missing state and unsupported architecture. Exact helper objects and write counts have no separate consumer. |
| 16, invalid Windows executable | Row 16 keeps the real Windows input. Linux injects the synchronous OS exception at spawn. |
| 17–19, argument corpus and exits 0, 23, 77 | Rows 13–14 retain the empty, quoted, ampersand, Windows path, Unicode and separator arguments. Zero needs its own row because a falsy fallback can lose it. 77 uses the same nonzero path as 23. |
| 20, statechart spawn | Rows 19–20 carry the early writer error and lifetime handoff. Ordinary rows 13–14 guard the converse, even with `statechart` as a later argument. |

No old row belonged to another suite. The C# checker, approval and cleanup logic and the
skill's own scripts remain with their existing owners. No other test or fixture was removed.

## Isolation

Each case resolves the real temporary directory, refuses the filesystem root and registers
cleanup immediately after allocating a unique folder. The copied package has its own home, temp,
working directory and native folder. Child processes get an explicit environment. Node can copy
`NODE_V8_COVERAGE` into a replacement environment, so inherited child dumps go inside the fixture.
The tests change no parent globals. They pass paths as arguments, and the Windows ZIP case
refuses quotes and wildcard brackets that would change PowerShell's interpretation of a path.

The installer sees simulated OS and HTTPS interfaces, with Node network permission absent and
file access limited to the package. Real tar and unzip ran on Linux with fixture bytes. The child
process permission allows those tools, which are outside Node's permission model. The only other
executables the launcher cases need are Node stand-ins. There was no live release traffic,
global installation, container, browser, Java or TLC run.

For the [DYD-1781](https://linear.app/bodnar-balazs/issue/DYD-1781) check I pointed temp through
a symlink into a disposable foreign project with a `dydo.json` above it. The path contained
spaces, a double quote, a literal backslash and Unicode. I supplied foreign home and Git settings,
`TAR_OPTIONS=--version`, conflicting platform, request and lifetime values and a foreign V8
destination. An initial probe set that last variable in the runner itself, which caused the runner
to write its own workers' coverage into the probe directory. Setting it inside the test workers
isolated the package children. All 20 passed, the comparison of names and file bytes was unchanged
and the real temp directory was empty. Both probes used only disposable host trees.

## Counts and time

Linux x64, Node 26.13.0, private home and temp, 4 GiB scope with swap disabled. This selection
uses the Node runner's four maintained npm files. No package manager runs inside the measurement.

```sh
node --test --test-reporter=tap npm/test/download.test.cjs npm/test/install.test.cjs npm/test/launcher.test.cjs npm/test/statechart.test.cjs
```

| Tree | Download / install / launcher / statechart | Pass / fail / skip | Five TAP durations in ms | Median |
|---|---|---|---|---|
| Base | 7 / 4 / 8 / 1 | 19 / 0 / 1 | 400.856, 399.376, 306.470, 340.119, 340.353 | 340.353 |
| Rebuilt | 9 / 3 / 6 / 2 | 20 / 0 / 0 | 429.847, 319.955, 344.232, 376.933, 621.364 | 376.933 |

Each command exited 0. The old skip was the Windows exception. Process creation and archive
work are included. The two sets ran on either side of the wipe on a shared machine and the
ranges overlap. These are elapsed times for different work, insufficient for a speed claim.
The four test files went from 531 lines and 20,963 bytes to 412 lines and 18,316 bytes.
The complete maintained Node selection, `node DynaDocs.Tests/coverage/node_tests.cjs`,
passed 75 of 75 with no skips in 1,141.427 ms. Its locked dependencies came from the offline cache.

## Red checks

The unmodified selection passed 20 of 20 before the faults and again after them. A disposable
driver under the host gate lock copied the package and tests for each fault, changed one matching
source fragment there, ran the same four-file TAP command from that copy's package directory
with paths starting at `test/`, and discarded the copy. Every run found 20 tests and exited 1
with the intended row red. No syntax failure counted. The first 20 fault numbers match their
target rows. The last column gives the observed failure, with additional failing rows where relevant.

| Fault | Deliberate change in the copy | What failed |
|---|---|---|
| 1–5 | In `lib/platform.js`, set one RID to `wrong` per run, in order linux-x64, linux-arm64, osx-x64, osx-arm64, win-x64 | Each corresponding request named `dydo-wrong.tar.gz` or `dydo-wrong.zip`. Only its own row failed. |
| 6 | In `install.js`, make the version comparison false | Current cache tried to download and exited 1 instead of 0. |
| 7 | In `lib/download.js`, raise the redirect limit from 5 to 6 | Seven requests instead of six. |
| 8 | Replace the HTTPS request error with `unknown` | Lost `network unavailable`. |
| 9 | Remove the failed stream's unlink | `dydo.tar.gz` remained on disk. |
| 10 | Accept the version without checking the binary | Missing binary returned 0 instead of 1. |
| 11 | Accept any nonempty installed version | Stale install returned 0 instead of attempting the upgrade and exiting 1. |
| 12 | Fail unsupported installation with exit 1 | Expected warning with exit 0. |
| 13 | In `bin/dydo.cjs`, exit with the child code or a truthy fallback of 1 | Zero became 1. |
| 14 | Force ordinary child exits to 0 | Lost 23 and row 19 lost 3. |
| 15 | Replace the reinstall command with `try again` | Missing npm recovery instruction. |
| 16 | Catch a synchronous spawn throw and exit 2 | `spawn UNKNOWN` exited 2 instead of 1. |
| 17 | Omit the OS message on the async error | Lost EACCES. |
| 18 | Ignore the signal branch | SIGTERM became success. |
| 19 | Always pass `windowsHide: false` | Statechart would open a console, exit 1 instead of 3. |
| 20 | Set the lifetime flag to 0 | The resume child printed 0 instead of 1 alongside its arguments. |
| 21–22 | Remove 301 then 302 handling separately | Rows 1–5 reported HTTP 301 or 302. The second fault also broke row 7. |
| 23 | Omit archive removal after extraction | Rows 1–5 retained an archive. |
| 24 | Omit chmod | Rows 1–4 failed executable access with EACCES. |
| 25 | Omit the successful version write | Rows 1–5 found no marker. |
| 26 | Stamp the version before downloading | Rows 7–9 found a marker and 11 read 3.6.0 instead of 2.0.0. |
| 27 | Point recovery at `vwrong` | Row 10 lost its package-specific URL. |
| 28 | Skip the unsupported launch branch | Row 12 got a path error and exit 1 instead of 2. |
| 29 | Filter falsy arguments | Rows 13–14 lost the empty argument. |
| 30 | Ignore statechart stdin | Row 19 got a null writer and exit 1. |
| 31 | Remove the writer error listener | Row 19 got an unhandled `native already exited` and exit 1. |
| 32 | End the writer immediately instead of attaching its listener | Row 19 detected the prematurely closed pipe. |
| 33 | Always hide the console | Rows 13–14 detected the loss of the ordinary console. |
| 34 | Drop the inherited environment from statechart | Row 19 lost the request value. |
| 35 | Truncate each argument at its first space | Rows 13–14 and 19–20 lost part of a value, including the saved request path. |
| 36 | Ignore ordinary stdin | Rows 13–14 lost the hook input. |
| 37 | Save a 404 response as an archive | Row 10 found `dydo.tar.gz` beside the marker. |
| 38 | Remove marker trimming in `lib/paths.js` | Row 6 downloaded again and exited 1. |

## Limits

Native Windows and macOS execution, a Windows desktop prompt check, real registry shims,
release downloads and native checker integration were outside this Linux run. The simulated
platforms prove request selection. Linux unzip and an injected exception cannot establish
PowerShell extraction or Windows spawn behavior. A pre-execution refusal left a separate
JavaScript metrics probe unrun. Combined gates, independent review and hosted CI remain open.
