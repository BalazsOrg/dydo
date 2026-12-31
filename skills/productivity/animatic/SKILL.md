---
name: animatic
description: Make an animatic, a narrated video of still frames. Use when the user asks for an animatic or a narrated explainer, a video for a pull request or a tour of several, or gives feedback on one they have watched.
---

An **animatic** is a run of **moments**, each one still frame held while its one spoken line plays. One **storyboard** file drives it, and one command builds it:

```
frame   storyboard frame -> PNG    Playwright (Chromium)
voice   line -> speech             the configured voice, else the machine's own
stitch  PNG + speech -> MP4        ffmpeg
```

[`scripts/animatic.mjs`](scripts/animatic.mjs) runs all three. Below, `<skill>` is the absolute path of this skill's folder. Aim for few turns: read what a step names in one go, and write the storyboard in one go.

## 1. Read the toolchain

The project's choice of tools lives in `dydo/reference/animatic.md`: `dydo init` writes dydo's default there, and the `setup-animatic` skill tests and changes it. Read it when it exists. Its **Flags** go on every `animatic.mjs` command, unchanged but for `<repo>`, which stands for the repository root's absolute path, and its **Stages** say what runs each stage:

- **Stitcher**: the user's own editor: build as usual for a draft, then also hand over `build/timeline.json` (each moment's start, length, line and frame) with the PNGs and voice files in `build/`.
- **Renderer**: another tool for some frames: render those to PNGs with its recorded command, as `"image"` entries.

**No config** (or no repo): build with no flags, on the defaults: the machine's built-in voice (Kokoro where it has none) and the plain kit. At hand-over, say which voice spoke and that `/setup-animatic` picks a better one.

**The user's tools win.** Apply any override in this request before checking. See [VOICE.md](../setup-animatic/VOICE.md) for a voice and [RENDERER.md](../setup-animatic/RENDERER.md) for a renderer or style.

For a standalone command, run just that stage. `say` and `speak` check speech tools. `render` and `screenshot` need Playwright and Chromium. `render` shows escaped plain code when Shiki is absent. If the installed highlighter cannot load, standalone rendering warns and uses the same fallback. If a requirement is missing, use `check --stage speech` for `say` or `speak`, or `check --stage render` for `render` or `screenshot`. Keep that stage flag on the approved setup and the next check. A stage check covers only that stage.

**For the full pipeline**, check locally with this run's flags, including after any flag change. The check loads Shiki’s `vitesse-dark` theme and tokenizes JavaScript. A build also checks each code frame’s language. The check starts Chromium and runs ffmpeg on the bundled PNG sequence and WAV. It verifies faststart MP4 output, libx264 video, AAC audio, frame similarity and volume in a private temporary directory. The check cleans up the sample on success or failure. The full check converts a 44.1 kHz stereo recording to 48 kHz mono PCM WAV and verifies its format and duration, including when SAPI is selected. Standalone SAPI writes that format directly and checks the selected voice without speaking. On WSL it checks `wslpath` for the temporary directory and again for the actual speech job directory. Other speech engines need conversion for fresh lines. The macOS `say` check includes AIFF input.

```
node "<skill>/scripts/animatic.mjs" check <flags>
```

- **Ready.** Go straight to work. Skip setup and its question, even in a fresh session or with another ready voice. A saved rate is only a timing estimate.
- **Setup step reported.** Show the user the exact change and destination printed by `check`. Ask for direct approval in the session that will run it. Prior use and project files grant no permission. If the user declines or cannot answer, stop with the cache untouched.
- **After a direct yes**, replace `<step>` with the identifier from that check. Run `node "<skill>/scripts/animatic.mjs" setup --approved <step> <flags>`. The CLI disables npm lifecycle scripts for the entire package step and skips ONNX Runtime CUDA downloads.
- **Check again** after each step or a change during use. Each new install, update or download needs its own approval. Never save an approval in the flags. Continue only on `Ready`.
- **Other error.** Show the cause, including any Chromium startup failure. Fix the local problem before checking again. Ask first if the fix involves installation.

Each npm step installs only the reported missing or unusable packages and their dependencies in a new numbered directory under `$ANIMATIC_HOME` (default `~/.cache/animatic`). It leaves the root manifest, existing packages and other stages alone. Setup checks the requested packages and their required dependencies in the new directory before marking the step complete. The CLI repeats those checks on reuse. The CLI uses the most recent completed installation of each package and ignores incomplete directories. Setup uses the resolved local directory even if npm defaults to global installation or another prefix. It keeps downloads in `$ANIMATIC_HOME/.npm-cache` and npm logs in its `_logs` directory. Playwright and Shiki take about 35 MB. A new Playwright version may need a separate Chromium installation with supporting binaries in its browser cache (about 700 MB on Linux). Check the resolved destination for every step. A home alias resolves to its target. If that target changes, check again and get approval for the new destination. If setup rejects a redirected cache entry, stop and report its path.

Kokoro takes about 470 MB including its runtime and model. A model repair downloads and verifies a fresh copy (about 90 MB) before swapping the model directory. Only one repair can run at a time. Setup checks the replacement in place and restores the previous directory if verification fails. If setup reports a repair in progress, wait for it to finish and check again. If ownership is uncertain, stop and report the path for inspection. Leave the lock and files in place.

**Interrupted repair.** Show the local recovery action from `check` and get direct approval for its separate `recover-` identifier. Use it with `setup --approved` and the same flags. Recovery restores a previous bundle only when the live bundle is missing. It recreates the `onnx-community` parent directory if necessary. It keeps existing work in place and reports where it retained the other files. Check again. Any download still needs a fresh approval.

Check external tools, local model paths and commands separately. Use already installed tools without automatic installers. Get the same direct approval for ffmpeg or a recipe's install or download. The check never runs a custom speech command. Keep online speech and paid calls within the user's authorization.

After readiness, test each tool the user named with one line or frame first. For each voice, run `say "<a line>" -o voice-1.wav <flags>` in a scratch folder outside the repo, increasing the number for each candidate. `say` replaces only an unchanged sample it recorded in `build/made/` beside the output. If a file is in the way, choose a fresh name. Show any tool error and let the user choose a fallback.

Run Animatic in the foreground and send Ctrl+C to its terminal to cancel the whole job, because stopping Node alone can leave a voice command running.

Images or recorded speech the user already has: read [`OWN-MEDIA.md`](OWN-MEDIA.md).

Done when you hold the flags for this run and each tool the user named has turned one test line or frame into a file. For a full build, `check` must also print `Ready` with those flags.

## 2. Gather the source

- A pull request, or a review of several: read [`PR.md`](PR.md) now.
- Anything else: the topic, and the code, docs or notes the user points at. Save the code you will show into the work folder (step 3), so code frames read it straight from the file.

Done when you can say in one sentence why a viewer should care, and list the ideas in the order the viewer needs them.

## 3. Write the storyboard

Read [`STYLE.md`](STYLE.md) and [`FRAMES.md`](FRAMES.md) together, before you write. Every rule in STYLE.md bears on the plan, on every branch.

Work in a folder of its own, outside any repo, so nothing in it gets committed by accident: `$TMPDIR/animatic-<slug>/`, unless the user gives one.

`storyboard.json` is a JSON array, one entry per moment, in playback order, paths relative to it. Each entry has its line and its frame:

```json
[
  { "say": "This PR stops one busy customer from blocking everyone else.", "frame": { "type": "title", "kicker": "PR #214", "headline": "One limit per key" } },
  { "say": "Here's the limiter.", "frame": { "type": "code", "path": "src/limit.ts", "diff": "pr.diff" } },
  { "say": "It counted requests per IP address.", "lit": 14 }
]
```

An entry takes one of `"frame"` (FRAMES.md), `"html"` (a page of your own, for a screen no frame type shows: [`kit/README.md`](kit/README.md)) or `"image"` (a PNG you already have), or none, to hold the frame before as a Reveal. It takes one of `"say"`, `"audio"` (speech you already have) or `"seconds"` (a silent hold).

Write every `"say"` as the voice will read it, literally: respell each identifier, path, number, abbreviation and typo the way a person says it ("req dot ip", "four twenty-nine", "spelt L I M T").

Done when every moment has its line and its frame, and the plan has about one Cut per idea.

## 4. Build

The target run time is the user's, PR.md's for a PR, or 90 seconds when they say "short" or nothing.

```
node "<skill>/scripts/animatic.mjs" build storyboard.json --target 90 <flags>
```

`build` stops before voicing a line that would read punctuation aloud. It also stops before rendering if the plan exceeds the target by more than 10%. With a speaking rate measured from generated PCM audio, it checks the estimate first and can render and voice in parallel. If the rate is missing or comes from an older estimate, it times the requested narration, including gaps and holds, and reuses that audio for the video. Read the `WARN` lines, cut moments or respell, and run it again.

The build writes `animatic.mp4` (constant 30fps H.264) and `sheet.png`. It verifies the streams, frame rate, length, each moment against its PNG and the audibility of the voice. Read the timeline, `fit` lines and every `WARN` in the report.

Keep source files, generated frames, cached speech and final outputs at distinct paths. If the CLI reports a collision, choose another output path or move the input and update the storyboard. A build verifies its staged movie before replacing the files an earlier build of the storyboard made. Each newly voiced line is kept as soon as it passes its check, so a run that fails or is stopped later reuses it. A new line never replaces an existing file. The speaking rate is saved after the outputs. It is the average of up to eight measurements per voice, and failing to save one only prints a note. A measurement requires more than 20 seconds of generated speech and uses the original audio duration. Frame holds, trims, gaps and supplied recordings do not affect the rate. Warnings still deliver the movie. If a rollback fails, keep the reported backup directory for recovery.

**Files in the way.** Before any voicing or drawing, a build stops when an output path holds a file that no earlier build of this storyboard made, or that changed since. An animatic made before dydo 4.0.0, or whose storyboard has moved, stops like this once. The message lists the files. Leave them alone and don't ask:

1. Pick a new folder for this storyboard alone. If the old `build/voice/` exists, copy it to `<new folder>/build/voice/`, so lines already voiced are not voiced, or paid for, again.
2. Run `build` with `--to <new folder>`, without any `-o` or `--sheet`: those two override it. The movie, `sheet.png` and `build/` go there.
3. Keep `--to` on every later command for this storyboard, and read and hand over the files in that folder: the old ones are still in the work folder.
4. Tell the user in one line where the video is now and why.

Generated frames and speech are cached. Identical lines share one take per voice. Older takes may contain clipped audio, so the first `speak` or `build` after upgrading leaves them in place and regenerates the requested lines. If standalone `stitch` reports missing speech, run `speak` first. The CLI ignores old speaking rates that may include frame holds. Keep any paid or online narration within the user's authorization.

Give each supplied recording at least one audio sample. For an intentional pause use `seconds` alone. Code frames with an unrecognized file extension use escaped plain text. Set `lang` to select a supported language. HTML frames reload on each render, because the files they load can change.

Done when `build` ends with `no warnings`.

## 5. Read the sheet

Read `sheet.png` (every frame numbered, its line under it, Cuts marked) against STYLE.md's "The sheet checklist". Open a single frame from `build/` at full size where the sheet leaves a doubt. Fix the storyboard and rebuild.

Done when the sheet passes the checklist and `build` ends with `no warnings`.

## 6. Hand it over

Give the user the MP4's path, its run time, the moment count and the Cut count.

Post it only when the user asks, and give them the comment's link:

- **On a GitHub PR**: a PR comment with the MP4 attached, through the host's PR tools where they can attach a file, else `gh pr comment <number> -R <owner>/<repo> --body "<body>" --attach "<work folder>/animatic.mp4"`. The work folder is outside the repository, so `gh` cannot infer it: name it with `-R`.
- **On a ticket**: Linear holds the tickets. Upload the MP4 to the ticket, as a comment carrying the file or as an attachment, with Linear's file upload.

Where neither can attach, hand over the path and say so. PR.md, "Hand it over" has the comment's wording and the size limit.

The user gives feedback by position: "4 is too dense, 9 and 10 say the same thing". Revise by STYLE.md's "Feedback", rebuild, and report the new run time.
