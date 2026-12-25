import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { test } from "node:test";
import { fixture, stopped, succeeds } from "./animatic-fixture.mjs";
import { handOn, standIns } from "./animatic-windows.mjs";
import { fillCommand } from "../../../skills/productivity/animatic/scripts/programs.mjs";

const windows = process.platform === "win32";
const onWindows = { skip: !windows && "cmd.exe runs the voice command on Windows only" };

// The fixture with its fake ffmpeg, but a real shell and a real voice program.
function voiced(t) {
  const f = fixture(t);
  f.put("tools.mjs", "const realSpawn = child.spawn;\n" + f.read("tools.mjs") + `
    const fakeSpawn = child.spawn;
    child.spawn = (command, args, options) => (options?.shell ? realSpawn : fakeSpawn)(command, args, options);
    syncBuiltinESMExports();
  `);
  f.put("voice.mjs", `
    import fs from "node:fs";
    fs.writeFileSync("heard.json", JSON.stringify(process.argv.slice(2)));
    fs.writeFileSync(process.argv[2] + ".wav", "voice");
  `);
  return f;
}

const speak = (f, command, env) => f.run("speak", ["--tts-command", command], env);
const node = `"${process.execPath}" voice.mjs`;
const line = `Tom's 50\\%PATHEXT% "two\u301d & echo x> second & rem $' | more $\` $& ^& \u00a5500 end\\\u00a5`;
// A double quote and what Windows may turn into one arrive as an apostrophe, and nothing stands as a backslash at the end.
const heardOnWindows = line.replace(/["\u301d]/g, "'") + " ";

// Job: trap: DYD-4281, a narration line or a folder name added a command of its own to the voice command.
for (const [form, command, skip] of [
  ["bare", `${node} {out} {text}`, false],
  ["piped", `echo x| ${node} {out} {text}`, false], // cmd.exe reads each side of a pipe twice
  ["quoted", `${node} "{out}" "{text}"`, false],
]) {
  test(`${form} {out} and {text} each reach the voice program as one argument`, { skip }, t => {
    const f = voiced(t);
    const folder = "a&copy story.json second&%PATHEXT%'s";
    f.put(`${folder}/story.json`, JSON.stringify([{ say: line, frame: { type: "title", headline: "Test" } }]));
    succeeds(speak(f, command, { STORY: `${folder}/story.json` }), /voiced 1 line/);
    const heard = JSON.parse(f.read("heard.json"));
    assert.equal(heard.length, 2, heard);
    assert.equal(heard[1], windows ? heardOnWindows : line);
    assert.ok(heard[0].startsWith(path.join(f.file(folder), "build")), heard[0]);
    assert.ok(!fs.existsSync(f.file("second")), "a second command ran");
  });
}

// Narration that runs `echo x> second` if sh reads any part of it as code, and splits if it is left unquoted.
const HOSTILE = "It's $(echo x> second) `echo x> second` \"a\"; echo x> second *  a[$(echo x> second)] \\ done";
const onSh = { skip: windows && "these are sh's forms" };

// Runs the filled command as sh, and as bash in its sh mode: both are a system's sh somewhere.
function underSh(t, command, check) {
  for (const [shell, ...mode] of [["sh"], ["bash", "--posix"]]) {
    const f = fixture(t);
    const line = fillCommand(command, { out: f.file("o"), text: HOSTILE });
    const result = spawnSync(shell, [...mode, "-c", line], { cwd: f.file("."), encoding: "utf8", env: { ...process.env, _animatic_text: "inherited" } });
    assert.ok(!result.error, `${shell}: ${result.error?.message}`);
    assert.ok(!fs.existsSync(f.file("second")), `${shell} ran the narration: ${line}`);
    check(f, `${shell}: ${line}\n${result.stderr}`);
  }
}

// Job: trap: DYD-4578 and DYD-4284, narration inside quotes, a default or a case ran as a command, and a bare
// placeholder inside "$( … )" was refused.
for (const [form, command, heard = HOSTILE] of [
  ["bare", "printf %s {text} > heard"],
  ["inside double quotes", 'printf %s "a {text} b" > heard', `a ${HOSTILE} b`],
  ["in a JSON body built inside \"$( )\"", 'printf %s "$(printf \'{"input":"%s"}\' {text})" > heard', `{"input":"${HOSTILE}"}`],
  ["quoted inside a quoted default", 'printf %s "${U:-"{text}"}" > heard'],
  ["bare inside a default", "printf %s ${U:-\"{text}\"} > heard"],
  ["in a case inside \"$( )\"", 'printf %s "$(case a in a) printf %s "{text}";; esac)" > heard'],
  ["in backquotes", 'printf %s "`printf %s {text}`" > heard'],
  ["in a function", "f() { printf %s {text} > heard; }; f"],
  ["as an argument of sh -c", "sh -c 'printf %s \"$1\" > heard' sh {text}"],
  ["after a comment and a line continuation", "# say it\nprintf %s \\\n {text} > heard"],
  ["piped into a script of its own", "printf %s {text} | sh -c 'cat > heard' || sh"],
]) {
  test(`a placeholder ${form} reaches sh as one value and runs nothing`, onSh, t => {
    underSh(t, command, (f, why) => assert.equal(fs.existsSync(f.file("heard")) && f.read("heard"), heard, why));
  });
}

// Job: trap: DYD-4578 and DYD-4284, where sh or a program evaluates what an expansion gives, the narration ran.
for (const command of [
  ": $(( {text} ))", "echo ${x:{text}}", "x[{text}]=1", 'sh -c "echo {text}"', "sh -c {text}", "bash -lc 'echo {text}'",
  "python3 -c \"print('{text}')\"", "node -e {text}", "osascript -e \"say \\\"{text}\\\"\"", 'eval printf %s "{text}"',
  "awk \"BEGIN{print {text}}\"", "ssh voice.example say {text}", 'trap "echo {text}" EXIT', "bash <<< {text}",
  "cat <<EOF\n{text}\nEOF", "echo '{text}'", "{text} | cat", "env A=1 {text}", "printf -v {text} x", "echo ${text}",
  // What a substitution gives, a pipe brings or a variable is read as.
  "trap \"$(printf %s {text})\" EXIT", "sh -c \"$(printf %s {text})\"", "bash <(printf %s {text})", "$(printf %s {text})",
  "printf %s {text} | sh", "echo {text} | xargs -0 sh -c", "BASH_ENV={text} bash speak.sh", "declare -i n; n={text}",
  ": \"$\\\n(( {text} ))\"", "time -p {text}",
]) {
  test(`sh is refused a placeholder in ${JSON.stringify(command)}`, onSh, () => {
    assert.throws(() => fillCommand(command, { out: "o", text: "t" }), /\{text\} in --tts-command cannot stand there/);
  });
}

// Job: contract: DYD-4578, the programs a voice command starts are not handed the narration in their environment.
test("the variable that holds the narration reaches no program the command starts", onSh, t => {
  underSh(t, "printf %s {text} > said; sh -c '[ -z \"${_animatic_text+x}\" ] && echo unseen > heard'",
    (f, why) => assert.ok(fs.existsSync(f.file("heard")), why));
});

// Job: trap: DYD-4578, a refused command must stop before it runs, with a reason.
test("sh is refused before the command runs", onSh, t => {
  const f = voiced(t);
  stopped(speak(f, `${node} {out} '{text}'`), /\{text\} in --tts-command cannot stand there: sh expands nothing inside single quotes/);
  assert.ok(!fs.existsSync(f.file("heard.json")));
});

// Job: trap: DYD-4575, a helper the voice command left running lost its stderr a second after the command ended.
test("a helper the voice command leaves running keeps its stderr, and the line does not wait for it", onSh, t => {
  const f = voiced(t);
  f.put("helper.sh", "n=0; while [ ! -e returned ] && [ $n -lt 100 ]; do sleep 0.1; n=$((n+1)); done\n"
    + "sleep 1.5\n[ -e returned ] && echo late >&2 && echo alive > wrote\n");
  const result = speak(f, `echo warming up >&2; sh helper.sh & ${node} {out} {text}`);
  succeeds(result, /voiced 1 line/);
  assert.match(result.output, /warming up/);
  f.put("returned", "");
  for (let n = 0; n < 100 && !fs.existsSync(f.file("wrote")); n++) Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, 100);
  assert.ok(fs.existsSync(f.file("wrote")), "the helper could not write after the run");
});

// Elsewhere the scripts are told they run on Windows. What these refuse, they refuse before a Windows program is needed.
function asWindows(t) {
  const f = voiced(t);
  if (windows) return { f, env: {} };
  const env = standIns(t, true);
  f.put("tools.mjs", 'Object.defineProperty(process, "platform", { value: "win32" });\n' + handOn + f.read("tools.mjs"));
  return { f, env: { ...env, PATH: "/" + env.STAND_INS } };
}

// Job: trap: DYD-4284, after \" cmd.exe and the program disagree about the quotes, so the program split the narration.
test("cmd.exe is refused a placeholder between \\\" before the command runs", t => {
  const { f, env } = asWindows(t);
  stopped(speak(f, `${node} {out} "{\\"input\\":\\"{text}\\"}"`, env), /\{text\} in --tts-command would not reach.*between plain double quotes/);
  assert.ok(!fs.existsSync(f.file("heard.json")));
});

// Job: trap: DYD-4283 and DYD-4294, Windows turns some characters of a path into a double quote for a program that
// is given it as an argument.
for (const [voice, verb, args, wayOut] of [
  ["a voice command", "speak", ["--tts-command", `${node} {out} {text}`], "--to <folder>"],
  ["espeak", "speak", ["--engine", "espeak"], "--to <folder>"],
  ["espeak saying one line", "say", ["--engine", "espeak", "-o", "a\u02ba b/sample.wav"], "-o <file>"],
]) {
  test(`${voice} is refused a path it cannot be given safely, at once and with a way out`, t => {
    const { f, env } = asWindows(t);
    f.put("a\u02ba b/story.json", f.read("story.json"));
    const result = f.run(verb, args, { ...env, STORY: "a\u02ba b/story.json" });
    stopped(result, new RegExp("cannot safely be given the path.*" + wayOut));
    assert.doesNotMatch(result.output, /retry/);
    assert.ok(!fs.existsSync(f.file("heard.json")));
  });
}

// The project holds a voice.cmd and a cmd.exe of its own, PATH names the current folder first, and no ComSpec is set.
function hostile(t) {
  const f = voiced(t);
  const installed = fs.realpathSync.native(fs.mkdtempSync(path.join(os.tmpdir(), "animatic installed ")));
  t.after(() => fs.rmSync(installed, { recursive: true, force: true }));
  const voice = name => `@echo ${name}>> ran\r\n@echo voice> "%~1.wav"\r\n`;
  fs.writeFileSync(path.join(installed, "voice.cmd"), voice("installed"));
  f.put("voice.cmd", voice("planted"));
  const system = path.join(process.env.SystemRoot, "System32");
  fs.copyFileSync(path.join(system, "where.exe"), f.file("cmd.exe"));
  const PATH = [".", f.programs.STAND_INS, installed, system].join(";");
  return { f, env: { PATH, ComSpec: undefined, COMSPEC: undefined } };
}

// Job: trap: DYD-4279, the voice command took its program or its shell from the current folder.
test("a voice command starts the installed program, not the one in the current folder", onWindows, t => {
  const { f, env } = hostile(t);
  succeeds(speak(f, "voice {out}", env), /voiced 1 line/);
  assert.equal(f.read("ran").trim(), "installed");
});

// Job: contract: DYD-4279, the changelog's form for a voice program in the current folder.
test("a voice command names a program in the current folder by its path", onWindows, t => {
  const { f, env } = hostile(t);
  succeeds(speak(f, ".\\voice.cmd {out}", env), /voiced 1 line/);
  assert.equal(f.read("ran").trim(), "planted");
});
