import assert from "node:assert/strict";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { test } from "node:test";
import { fixture, stopped, succeeds } from "./animatic-fixture.mjs";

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
  ["quoted", `${node} "{out}" "{text}"`, onWindows.skip],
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

// Job: trap: DYD-4283, Windows turns some characters of a path into a double quote for the voice program.
test("a folder whose name cannot be given safely is refused with a way out", onWindows, t => {
  const f = voiced(t);
  f.put("a\u02ba b/story.json", f.read("story.json"));
  stopped(speak(f, `${node} {out} {text}`, { STORY: "a\u02ba b/story.json" }), /cannot safely be given the path.*--to <folder>/);
  assert.ok(!fs.existsSync(f.file("heard.json")));
});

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
