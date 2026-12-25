# The voice

A voice is one flag on every `animatic.mjs` command: `--engine` (with `--voice`) for an engine the script drives itself, or `--tts-command` for anything else. Check readiness, then test a candidate with `say` (SKILL.md step 3) before recommending it to the user by name.

## The engines the script drives

With no voice flag, the script takes the first engine the machine has, in this order:

```
say        macOS built-in            --voice Samantha, Daniel ... (say -v '?' lists them)
sapi       Windows built-in, also    --voice "Microsoft Zira Desktop" ... (the name, in full)
           from WSL via powershell.exe
espeak-ng  Linux, if installed       --voice en-gb, en-us ...
espeak     Linux, if installed
kokoro     none of the above         --voice af_heart (default), af_bella, am_michael,
                                      bf_emma, bm_george ...
```

The built-in voices are free and instant, and sound robotic. Kokoro-82M is a local model run on the CPU: free, no key, faster than real time, and the best-sounding of the five; `check --engine kokoro` reports the next missing component. Ask before each setup step. Kokoro takes about 470 MB including its runtime and the 90 MB model. `--engine` picks any engine in the table by name; `spd-say` cannot write a file, so it is not one.

## Any other engine: `--tts-command`

The script runs the command once per line through the shell:

- The line arrives on **stdin**, and as `{text}`, already quoted for the shell. A command uses one or the other.
- Make `{text}` or `{out}` an argument, part of one (`{out}.mp3`) or the file of a redirect (`> {out}.mp3`), bare or in double quotes, also inside `$( … )`, backquotes and `( … )`. It arrives as one argument, whole: `sh` gets the value in a variable that is not exported, never in the command's text. In single quotes, a comment, a here-document, arithmetic, `${ … }` or `[[ … ]]`, right after a `$` or `\`, after an open `[` that is part of a word, as in `V[{text}]` (the command `[ … ]` is fine), or after syntax the check does not read, the command is refused before anything is voiced, and the message names a form that works.
- **What your command does with that argument is not checked.** A command that treats its argument as code, such as `eval`, `sh -c "speak {text}"` or `python -c`, will run a line of narration as code. So will `ssh voicebox speak {text}`, on the other machine: ssh hands its words to a shell there. And where a program's name stands, as in `{text}` or `env {text}`, the line is run as a program. Give the text to a program on this machine as an argument, as in `speak {text}`, or on stdin, as in `ssh voicebox speak > {out}.mp3`.
- A line that starts with `-` is an option to a program that gets it as an argument, and after `node -e '…'` or `perl -e '…'` it can run as code: `--eval=…` for node, `-e…` for perl. Put `--` before `{text}` there, or use stdin.
- A program your command leaves running, such as a speech server, keeps filling a temporary file with its stderr until it ends. Send its output to a file of your own or to `/dev/null`: on Linux and macOS, `server > server.log 2>&1 &`. cmd.exe has no such `&`: there, start the server yourself before the run.
- On Windows the shell is cmd.exe: put the command's own arguments in double quotes, and name a program in the current folder by its path, such as `.\voice.exe`. A placeholder there stands bare or between plain double quotes, never between `\"`; cmd.exe keeps it one argument, and a program that reads that argument as code still runs it. There `{text}` arrives with `'` for each double quote and for U+02BA, U+030E, U+301D, U+301E and U+FF02, with a space for each line break, and with a space after a yen sign, won sign, U+2216 or U+FF3C that ends the line or stands before `%`; stdin holds the line unchanged.
- `{out}` is a path **with no extension**. The command writes `{out}.wav`, `{out}.mp3`, `{out}.aiff` or whatever its tool produces; the script converts it.
- Speech is cached per line and per command string, so changing the command re-voices everything.
- A line whose command fails, writes nothing or writes an empty file (edge-tts's "No audio received") is retried 3 times with a short backoff, then the run stops and names the line. An empty file is never cached. The same holds for every engine.

Use an installed executable. For Piper, pass the path to a downloaded model. Check the remaining tools in any pipeline yourself before running it.

For an engine with flags not shown below, read its `--help` and build the command the same way: text in, one audio file at `{out}.<ext>` out.

## Recipes

These are written for `sh`.

Free and online, Microsoft's neural voices with no key (`edge-tts --list-voices` lists them; `en-GB-RyanNeural`, `en-US-AriaNeural`, `en-US-AndrewNeural` are good narrators):

```
# pipx install edge-tts
--tts-command 'edge-tts --voice en-GB-RyanNeural --text {text} --write-media {out}.mp3'
```

Free and local:

```
# Piper (pipx install piper-tts; download a voice .onnx first)
--tts-command 'piper --model ~/voices/en_US-lessac-medium.onnx --output_file {out}.wav'
```

Paid and keyed. The command reads the key from the environment, so the config names the variable and never holds its value:

```
# OpenAI
--tts-command 'jq -Rs "{model:\"gpt-4o-mini-tts\",voice:\"alloy\",input:.}" | curl -sf https://api.openai.com/v1/audio/speech -H "Authorization: Bearer $OPENAI_API_KEY" -H "Content-Type: application/json" -d @- -o {out}.mp3'

# ElevenLabs
--tts-command 'jq -Rs "{text:.,model_id:\"eleven_multilingual_v2\"}" | curl -sf "https://api.elevenlabs.io/v1/text-to-speech/<voice-id>" -H "xi-api-key: $ELEVENLABS_API_KEY" -H "Content-Type: application/json" -d @- -o {out}.mp3'
```

The `$` stays literal inside the single quotes, so the shell the script spawns expands it at run time, from the environment the build runs in.
