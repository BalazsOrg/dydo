import assert from "node:assert/strict";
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
  ["quoted", `${node} "{out}" "{text}"`, !windows && "sh runs what a value holds inside double quotes, so there the form is refused, below"],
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

// Job: trap: DYD-4284, inside the user's own double quotes sh ran what the narration held.
test("sh is refused a placeholder inside the user's quotes before the command runs",
  { skip: windows && "cmd.exe holds a value inside double quotes: the quoted case above" }, t => {
    const f = voiced(t);
    f.put("story.json", JSON.stringify([{ say: "Hello $(echo x> second) world", frame: { type: "title", headline: "Test" } }]));
    stopped(speak(f, `${node} {out} "{text}"`), /\{text\} in --tts-command would not reach the voice program as one argument/);
    assert.ok(!fs.existsSync(f.file("second")), "a second command ran");
    assert.ok(!fs.existsSync(f.file("heard.json")));
  });

// Job: trap: DYD-4284, refusing a placeholder must not refuse a recipe VOICE.md gives.
test("every recipe in VOICE.md is accepted by sh", { skip: windows && "the recipes are written for sh" }, () => {
  const guide = fs.readFileSync(new URL("../../../skills/productivity/setup-animatic/VOICE.md", import.meta.url), "utf8");
  const recipes = [...guide.matchAll(/^--tts-command '(.*)'$/gm)];
  assert.equal(recipes.length, 4);
  for (const [, recipe] of recipes) fillCommand(recipe, { out: "o", text: "t" });
});

// A line longer than a pipe holds, so that writing it to a command that reads none of it fails every time.
const longLine = f => f.put("story.json", JSON.stringify([{ say: "A long line. ".repeat(100000), frame: { type: "title", headline: "Test" } }]));

// Job: trap: DYD-4511, a command that ended before it read the line ended the run with a bare "write EPIPE".
test("a voice command that fails before it reads the line is retried and named like any other failure", t => {
  const f = voiced(t);
  longLine(f);
  f.put("fail.mjs", 'console.error("no such voice"); process.exit(3);');
  const result = speak(f, `"${process.execPath}" fail.mjs {out}`);
  stopped(result, /entry 1: the voice failed 4 times on "A long line\..*exited 3: no such voice/);
  assert.match(result.output, /retry 3 of 3/);
  assert.doesNotMatch(result.output, /EPIPE/);
});

// Job: trap: DYD-4511's twin, a command that reads none of its input and writes the take has succeeded.
test("a voice command that reads none of the line and writes its take succeeds", t => {
  const f = voiced(t);
  longLine(f);
  succeeds(speak(f, `${node} {out}`), /voiced 1 line/);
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
