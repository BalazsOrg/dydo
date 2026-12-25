---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4294 - Animatic refuses a voice command it cannot fill safely, and stops cleanly

## Summary

`/animatic`:

- **`sh` no longer runs a narration line that a `--tts-command` puts in its command** on Linux and macOS. It now gets
  `{text}` and `{out}` in variables, so a placeholder works bare, in double quotes, inside `"$( … )"` and as the file of a
  redirect. Where `sh` would lose or run the value, such as in single quotes, a here-document, arithmetic, `[[ ]]` or
  `eval`, the command is refused before anything is voiced, and the message names a form that works. (DYD-4284,
  DYD-4649)
- **Shells, `python`, `node`, `perl`, `flock` and `ssh` in a `--tts-command`** are checked by a coarse rule that errs
  towards refusing: name the script or the whole code first, and the value after it. One that is given nothing to run
  is refused, because the line is on its stdin. `ssh` gets the line on stdin only. A command that did otherwise has to
  change. Nothing is promised of any other program, `awk`, `sed`, `script` and `osascript` among them, of a program
  named through a variable, or of what a script or code does with the value. On Windows `{text}` between `\"` is
  refused; a program that reads an argument as code still runs it there. (DYD-4650)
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
  writes after the run has ended is not shown, and fills the disk until the program ends: send its output to a file of
  your own or to `/dev/null`. (DYD-4575, DYD-4648)

The fixture's Windows stand-ins also catch a start of `powershell.exe`, or any stand-in's name with `.exe`, without a
folder. (DYD-4285)

## Files Changed

- `skills/productivity/animatic/scripts/` and its `PROVENANCE.md`
- `skills/productivity/setup-animatic/VOICE.md`
- the Animatic tests in `DynaDocs.Tests/coverage/tests/`
