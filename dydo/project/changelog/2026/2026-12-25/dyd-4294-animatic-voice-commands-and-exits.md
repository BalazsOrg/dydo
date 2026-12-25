---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4294 - Animatic refuses a voice command it cannot fill safely, and stops cleanly

## Summary

`/animatic`:

- **`{text}` and `{out}` in a `--tts-command` reach a program as one argument, whole, or the command is refused.** On
  Linux and macOS `sh` now gets them in variables that are not exported, never in the command's text, so a placeholder
  works bare, in double quotes, and inside `$( … )`, backquotes and `( … )`. In single quotes, a comment, a
  here-document, arithmetic, `${ … }` or `[[ … ]]`, right after a `$` or `\`, after an open `[` that is part of a word, as
  in `V[{text}]`, or after syntax the check does not read, the command is refused before anything is voiced, and the
  message names a form that works. On Windows `{text}` between `\"` is refused. (DYD-4284, DYD-4663, DYD-4674)
- **What a `--tts-command` does with that argument is not checked.** One that treats it as code, such as `eval`, `sh -c` or
  `python -c`, still runs a line of narration as code, and `ssh host speak {text}` runs it on the other machine: give
  ssh the line on stdin. A placeholder where a program's name stands runs the line as a program. `node -e` and
  `perl -e` can run a line that starts with `-`, unless `--` stands before it. (DYD-4661, DYD-4675)
- **On Windows, a build folder that a voice cannot be given safely** is refused at once, without retries, for espeak as
  well as a voice command, and `say` is told to use `-o`. (DYD-4294)
- **A voice command's stderr is no longer your terminal.** It goes to a log beside the take, and dydo shows what arrives
  there as it arrives. A program that draws progress only on a terminal looks different. (DYD-4575)
- **A voice command that ends before it reads the line** ended the run with a bare `write EPIPE`. It is now judged by
  how it ended: a failure is retried and names the line, the exit status and the command's error, and a command that
  succeeded succeeds. (DYD-4511)
- **`build` refuses files in the way before** its readiness checks and before the voice model loads. (DYD-4017)
- **A failed build could hang for ever** on Node 26 after printing its error. That is now far rarer, not gone: under
  load about 1 failing build in 9,000 still hung. (DYD-3978)
- **A failed or stopped build left browser folders** in the temporary directory. It now removes them, also when it is
  stopped while the browser starts. A voice command started meanwhile keeps your own `TMPDIR`. (DYD-3926, DYD-4576)
- **A program a voice command leaves running**, such as a local speech server, can go on writing to stderr. What it
  writes after the run has ended is not shown, and fills the disk until the program ends: send its output to a file of
  your own or to `/dev/null`. (DYD-4575, DYD-4648)

The fixture's Windows stand-ins also catch a start of `powershell.exe`, or any stand-in's name with `.exe`, without a
folder. (DYD-4285)

## Files Changed

- `skills/productivity/animatic/scripts/` and its `PROVENANCE.md`
- `skills/productivity/setup-animatic/VOICE.md`
- the Animatic tests in `DynaDocs.Tests/coverage/tests/`
