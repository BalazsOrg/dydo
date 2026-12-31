# Animatic provenance

Source: [mattpocock/skills, skills/in-progress/animatic](https://github.com/mattpocock/skills/tree/71009050da79506823464512ee76d71bbc014ce1/skills/in-progress/animatic),
commit `71009050da79506823464512ee76d71bbc014ce1`, the head of the open pull request
[#1422](https://github.com/mattpocock/skills/pull/1422). The skill is on neither upstream `main`
nor the pin the other adapted skills record. MIT, Copyright (c) 2026 Matt Pocock; the license
text is in the repository's `third-party-notices/mattpocock-skills.md`.

dydo maintains the adapted CLI in `scripts/animatic.mjs`, its local readiness and installation
logic in `toolchain.mjs`, package checks in `packages.mjs`, `dependency-scope.mjs`
and `import-boundary.mjs`,
model replacement and recovery in `model-repair.mjs`, the
extracted speech and video stages in `speech.mjs` and `stitch.mjs`, and the shared
ffmpeg commands, readiness check and temporary folders in `media.mjs`. `native-speech.mjs` checks native
speech requirements. `programs.mjs` finds the programs they start and fills in the voice command, and `sh-places.mjs`
says how each placeholder of that command stands for `sh`. `outputs.mjs` plans and publishes files, and `made.mjs` records which files a build or `say` made.
All fourteen enter Node measurement.
The PNG, WAV and concat list in `probe/` are original dydo test inputs for this check.
Only `scripts/frames.mjs` and `kit/house.css` still match their
upstream blobs.

Local changes to `kit/`:

- The six HTML pages drop their header comments: dydo keeps no comment in a skill file.
- `kit/README.md` adds a section, "The examples", with each page's advice, and its rule 4 also
  names a session's lines and warns off a formatter.

The instructions read flags from `dydo/reference/animatic.md`, check local readiness before
use, and reserve acquisition for one approved step at a time. The check starts Chromium
with a temporary profile. It checks H.264 and AAC in a temporary faststart MP4 using
the stitcher's file output. It tests conversion of recordings and fresh speech to
48 kHz mono PCM WAV and checks the selected SAPI voice when applicable.
Sheet HTML, speech sources, converted takes, stitch inputs and verification
lists use private temporary directories. Commands check declared inputs for output
collisions. A build replaces only unchanged files an earlier build of the storyboard made.
`say` checks its own samples the same way. Both stage deliverables
privately. A build keeps each checked take as it is voiced and saves the speaking rate after
publication. It verifies the staged movie before
publication and rolls back earlier replacements if publication fails. Screenshots use
the same Playwright discovery as rendering.
Speech and rendering support separate checks. Each npm step installs its missing
packages and dependencies in a fresh project under the resolved home. It verifies
their required dependencies before enabling the project and again during use.
The CLI checks selected exports and actual imports against the installation directory.
It exercises Shiki’s theme, language loading and tokenization before use. Node
versions without synchronous module hooks use the asynchronous ESM loader and
a CommonJS resolution check. Before Node 18.19, the CLI starts Node with the loader
before dispatching the command. Existing installs remain available
for other stages. Setup binds each acquisition
to its resolved directory, disables npm lifecycle scripts and ONNX Runtime CUDA downloads,
keeps npm downloads and logs under the local home and serializes model replacement
through verification and rollback.
Interrupted repairs have a separate local recovery step. Standalone rendering keeps the upstream plain-code fallback.
The CLI validates the selected Kokoro voice table locally and checks Shiki's
resolved entry before import. Speech failures and decoding errors discard
the failed attempt. Repeated lines share one take. Older takes and rates
remain on disk, and the CLI reuses only takes and measurements from the
checked speech pipeline.
The speech sample reports its rate. Builds time narration when the rate is unknown
and builds with over 20 seconds of generated speech refine estimates from the full
PCM samples before playback trimming, gaps and holds.
The instructions also cover GitHub PRs, Linear tickets,
the PR's intended merger and the `<repo>` path placeholder. The
upstream `skills/in-progress/setup-animatic/` is adopted beside it, at the same commit, as
`skills/productivity/setup-animatic/`; its own `PROVENANCE.md` records its tailoring.

## Upstream JavaScript blobs

Each upstream JavaScript file under `scripts/` at the pin, with its Git blob hash as
`git ls-tree` prints it. dydo's assurance gates measure a local file under `scripts/` whose blob
hash differs from its line here, or that has no line. A byte-identical file stays vendored upstream
code. Change this list only when the pin moves.

```upstream-blobs
aa9565e49c6b1cb1a40cc0ed8647805bccc8da03  scripts/animatic.mjs
6c622f32cf43eeb0368c71dc5d92f127931a14db  scripts/frames.mjs
```
