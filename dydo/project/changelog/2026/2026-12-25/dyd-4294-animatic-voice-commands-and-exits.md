---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4294 - Animatic refuses a voice command it cannot fill safely, and stops cleanly

## Summary

`/animatic`:

- **A `--tts-command` placeholder that would not be read as one argument is refused** before anything is voiced, with a
  message that names the form that works. On Linux and macOS a command with `"{text}"` or `'{text}'` is now refused:
  write `{text}` outside quotes. Inside double quotes `sh` ran what the narration held. On Windows `"{text}"` still
  works; `{text}` between `\"` is refused. (DYD-4284)
- **On Windows, a build folder that a voice cannot be given safely** is refused at once, without retries, for espeak as
  well as a voice command, and `say` is told to use `-o`. (DYD-4294)
- **A voice command that ends before it reads the line** ended the run with a bare `write EPIPE`. It is now judged by
  how it ended: a failure is retried and names the line, the exit status and the command's error, and a command that
  succeeded succeeds. (DYD-4511)
- **`build` refuses files in the way before** its readiness checks and before the voice model loads. (DYD-4017)
- **A failed build could hang for ever** on Node 26 after printing its error. It now exits. (DYD-3978)
- **A failed or stopped build left browser folders** in the temporary directory. It now leaves none. (DYD-3926)

The fixture's Windows stand-ins also catch a start of `powershell.exe`, or any stand-in's name with `.exe`, without a
folder. (DYD-4285)

## Files Changed

- `skills/productivity/animatic/scripts/` and its `PROVENANCE.md`
- `skills/productivity/setup-animatic/VOICE.md`
- the Animatic tests in `DynaDocs.Tests/coverage/tests/`
