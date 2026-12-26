---
area: reference
type: reference
---

<!-- Adapted from mattpocock/skills setup-animatic at 71009050da79506823464512ee76d71bbc014ce1 (PR #1422) (MIT). -->

# Animatic

These are dydo's default `animatic` tools for this repo. Run `check` with the flags below first. If the tools are ready, use them immediately. Run `setup-animatic` only to choose or change tools.

## Flags

Pass these, unchanged but for `<repo>` (the repository root's absolute path), to every `animatic.mjs` command including `check`, `build`, `say` and any approved `setup`. Speech is cached per voice flag, so a run with different flags re-voices every line.

```
--engine kokoro --voice af_heart
```

Before a full build, run `check` with these flags. On `Ready`, skip setup and its question, even in a fresh session. If `check` reports a setup step, show the user the change and its destinations. Get direct approval in the current session for that step alone. Run `setup --approved <step>` with the identifier from `check` and the same flags, then check again. Each install, update or download needs separate approval.

## Stages

- **Voice** uses Kokoro `af_heart` on the CPU, offline and without a key. The packages and model take about 470 MB under `$ANIMATIC_HOME` (default `~/.cache/animatic`). The CLI configures npm to skip ONNX Runtime CUDA downloads during package setup.
- **Renderer**: generated frames on the kit (Playwright).
- **Style**: the plain kit.
- **Stitcher**: ffmpeg, through `build`.

## Secrets

None.

## Tested

Not yet on this machine: this is dydo's shipped default.
