---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4294 - Animatic refuses a voice command it cannot fill safely, and stops cleanly

## Summary

`/animatic`:

- **A narration line can no longer run as a command through a `--tts-command`** on Linux and macOS. `sh` now gets
  `{text}` and `{out}` in variables, so a placeholder works bare, in double quotes and inside `"$( … )"`. It is refused,
  before anything is voiced, in single quotes, a here-document or arithmetic, as a program's name, in a command that
  pipes into a shell, and where `eval`, `ssh`, `sh -c`, `python -c` or their like would run it. A command that relied on one of those forms has to give the
  value as an argument of its own or read the line from stdin. A program that runs its arguments as code in a way of
  its own still does, and so can what the command does with a copy it keeps in a variable or a file. On Windows `{text}` between `\"` is refused; a program that reads an argument as code still runs
  it there. (DYD-4284)
- **On Windows, a build folder that a voice cannot be given safely** is refused at once, without retries, for espeak as
  well as a voice command, and `say` is told to use `-o`. (DYD-4294)
- **A voice command that ends before it reads the line** ended the run with a bare `write EPIPE`. It is now judged by
  how it ended: a failure is retried and names the line, the exit status and the command's error, and a command that
  succeeded succeeds. (DYD-4511)
- **`build` refuses files in the way before** its readiness checks and before the voice model loads. (DYD-4017)
- **A failed build could hang for ever** on Node 26 after printing its error. That is now far rarer, not gone: under
  load about 1 failing build in 9,000 still hung. (DYD-3978)
- **A failed or stopped build left browser folders** in the temporary directory. It now removes them, also when it is
  stopped while the browser starts. A voice command started meanwhile keeps your own `TMPDIR`. (DYD-3926, DYD-4576)
- **A program a voice command leaves running**, such as a local speech server, can go on writing to stderr. What it
  writes after the run has ended is not shown. (DYD-4575)

The fixture's Windows stand-ins also catch a start of `powershell.exe`, or any stand-in's name with `.exe`, without a
folder. (DYD-4285)

## Files Changed

- `skills/productivity/animatic/scripts/` and its `PROVENANCE.md`
- `skills/productivity/setup-animatic/VOICE.md`
- the Animatic tests in `DynaDocs.Tests/coverage/tests/`
