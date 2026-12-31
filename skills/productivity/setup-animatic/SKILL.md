---
name: setup-animatic
description: "Choose the tools the animatic skill uses in this repo (voice, renderer, style, stitcher), test each one, and record them in dydo/reference/animatic.md. Skip this skill when the configured tools are ready, even for the first animatic. Run it to choose or change tools."
disable-model-invocation: true
---

# Setup Animatic

Pick the tool for each stage of the `animatic` pipeline, prove each one works on this machine, and record the choices in `dydo/reference/animatic.md`, where the `animatic` skill reads them on every run:

```
renderer  storyboard frame -> PNG    generated frames on the kit (Playwright)
voice     line -> speech             the machine's built-in voice, or any engine
stitcher  PNG + speech -> MP4        ffmpeg
style     the look of every frame    the plain kit, or the user's own CSS
```

This skill needs the `animatic` skill installed beside it. Below, `<animatic>` is the absolute path of that skill's folder (`../animatic` from this one), and the script is `<animatic>/scripts/animatic.mjs`.

## 1. Explore

Gather the facts yourself before asking anything; the decisions are the user's, the facts are yours.

- `dydo/reference/animatic.md`: does a config already exist? Then this run changes it, and its current choices are the recommended answers. `dydo init` writes dydo's shipped default there, which counts as a config.
- Node 18+, `ffmpeg` and `ffprobe` on `PATH`.
- The voices this machine has: the built-in engine (`say` on macOS, SAPI on Windows or from WSL via `powershell.exe`, `espeak-ng`), and any of `edge-tts`, `piper` or `kokoro` already installed.
- Which TTS API keys are set, by name only: `test -n "$OPENAI_API_KEY"`, `test -n "$ELEVENLABS_API_KEY"`. Never print a key's value.
- A stylesheet, brand colours or slide template in the repo, if the user mentioned one.

Done when you can fill in a recommended answer for every stage.

## 2. Interview

Work in **rounds**. A round asks every question you can ask now, numbered, each with your recommended answer, and waits for the user's answers before the next round. Word each question so "yes" accepts the recommendation:

```
❓ **Q1** - **Voice**: <the options, one line each, and what they cost>

➡️ <your recommended answer>
```

**Round 1** asks one question per stage. With a config, recommend its choice for each stage. Without one, recommend as below:

1. **Voice.** The question that matters most: the built-in voices are free and instant, and robotic. Recommend, in order: a keyed API whose key is already set (ElevenLabs, OpenAI); else edge-tts with a neural voice (free, online, no key); else Kokoro (free, local, offline); the built-in voice only when the user wants zero setup. [`VOICE.md`](VOICE.md) has every engine and its recipe.
2. **Renderer.** Recommend generated frames on the kit. Another tool (mermaid-cli, Remotion stills, screenshots of a running app) is in [`RENDERER.md`](RENDERER.md).
3. **Style.** Recommend the plain kit, or the repo's own stylesheet if exploration found one (RENDERER.md, "A style of their own").
4. **Stitcher.** Recommend ffmpeg, through `build`. The alternative is the user's own editor: `build` still makes a draft MP4, and hands over `build/timeline.json` (each moment's start, length, line and frame) with the PNGs and voice files in `build/`.

**Later rounds** follow from the answers: which voice of the chosen engine, the environment variable a key lives in, the path of the stylesheet. For a voice, offer two or three candidates and voice the same sample line in each (step 3), so the user picks by ear.

When the user gives every answer up front, skip the questions: take their answers, and ask only what they left open.

Done when every stage has an answer the user gave or accepted.

## 3. Test each choice

For each candidate, follow [animatic's local check and approval steps](../animatic/SKILL.md#1-read-the-toolchain) before testing. Run `node "<animatic>/scripts/animatic.mjs" check <flags>`. On `Ready`, skip setup and its question. For a missing component, get direct approval for the single step reported by `check`. Use its identifier in `setup --approved <step> <flags>`, then check again. An interrupted model repair has a separate local recovery step. Get fresh approval for any subsequent download. Choosing a tool gives no permission to install or download it.

A choice is saved only once it works. Collect the flags as you go: the voice flag (`--engine` and `--voice`, or `--tts-command`) and the style flag (`--css`). In a scratch folder outside the repo:

- **Voice**: use a different file for each candidate (`voice-1.wav`, `voice-2.wav`, `voice-3.wav`) and give the user all the files labelled by voice. Use the same line each time:
  ```
  node "<animatic>/scripts/animatic.mjs" say "Here's the change, and why it matters." -o voice-1.wav <flags>
  ```
  It prints the voice by name and its words per second.
- **Renderer, style and stitcher together**: build a one-moment storyboard with every flag, and read the PNG:
  ```json
  [{ "say": "This is a test of the animatic toolchain.", "frame": { "type": "title", "kicker": "Setup", "headline": "Toolchain test" } }]
  ```
  ```
  node "<animatic>/scripts/animatic.mjs" build storyboard.json --target 0 <flags>
  ```
  For another renderer, render one frame with its recipe and build with it as an `"image"` entry instead.

A failing test is shown to the user with its error. Fix it, or put the choice back to them; picking a fallback is their call.

Done when `say` wrote a file in the chosen voice, `check` printed `Ready`, and the test `build` ended with `no warnings` and a PNG in the chosen style.

## 4. Write the config

Write `dydo/reference/animatic.md` from [`animatic.md`](animatic.md), the seed template: its frontmatter, the flags exactly as tested with the repository root written as `<repo>`, one line per stage, and each secret's variable name. A key's value lives only in the environment; the config names the variable (`$ELEVENLABS_API_KEY`), and the command reads it from there. Show the user the file before writing it, and update an existing one in place.

Then add this line under `## Contents` in `dydo/reference/_reference.md` when it is missing:

```markdown
- [Animatic](./animatic.md) - the animatic skill's voice, renderer, style and stitcher
```

Done when the config holds the tested flags and no secret value, the pointer line is in place, and `dydo check` passes.
