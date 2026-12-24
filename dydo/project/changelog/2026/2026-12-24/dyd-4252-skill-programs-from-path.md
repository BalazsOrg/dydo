---
area: project
type: changelog
date: 2026-12-24
---

# DYD-4252 - Shipped scripts start installed programs only

## Summary

On Windows, a program started by its name alone is looked for in the current folder first. A repository
that held a file called `ffmpeg.exe`, `powershell.exe` or `git.exe` could so have it run by dydo's own
scripts, with the user's rights. Linux and macOS were never affected.

- **`/animatic`** starts `ffmpeg`, `ffprobe`, `espeak` and PowerShell by the full path of the first one
  on `PATH`. A voice command given with `--tts-command` no longer picks up a program, or its shell, from
  the current folder either; name such a program by its path, as in `.\voice.exe`.
- **`/statechart`** starts PowerShell from the Windows system folder.
- **`dydo-check-structure`**, from `eslint-plugin-dydo`, starts the `git` on `PATH`.

An empty or relative entry in `PATH` is passed over. dydo's own commands follow the same rules.

Two more ways for a repository to have a program run are closed, on every system:

- **A narration line or a folder name** could add a command to a `--tts-command`. Each now reaches the
  voice program as one argument. On Windows, `{text}` and `{out}` had never been quoted for its shell.
- **`dydo-check-structure`** ran the programs a repository's own `.git/config` can name for git: one that
  watches files (`core.fsmonitor`) and one that fetches a missing object. It now tells git to use neither.

## Files Changed

- `skills/productivity/animatic/scripts/`, with the new `programs.mjs`
- `skills/engineering/statechart/scripts/windows.ts` and its hashes in `Resources/Statechart/`
- `lint/eslint-plugin-dydo/bin/dydo-check-structure.mjs`
- the tests beside them, with the new `DynaDocs.Tests/coverage/tests/animatic-planted.test.mjs`
