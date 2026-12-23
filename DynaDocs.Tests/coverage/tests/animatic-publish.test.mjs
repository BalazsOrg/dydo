import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { test } from "node:test";
import { fixture, stopped, succeeds } from "./animatic-fixture.mjs";

const rateKey = "kokoro:af_heart";
const long = { SYNTH_OK: "1", WPS: String(20 / 22), EXPECT_FRAMES: "660" };

function scene(t, extra = "") {
  const f = fixture(t);
  f.put("art.png", "art");
  f.put("story.json", JSON.stringify([{ image: "art.png", say: "A line", seconds: 22 }]));
  f.put("tools.mjs", f.read("tools.mjs") + extra + "\nsyncBuiltinESMExports();");
  return f;
}

function clean(f) {
  const tree = fs.readdirSync(f.file("."), { recursive: true }).map(name => path.basename(name));
  assert.deepEqual(tree.filter(name => name.startsWith(".animatic-") || name.startsWith("rates.json.")), []);
  assert.equal(f.actions(), "");
}

// Job: trap: DYD-3714, a second build saved its rate first and the finished video was thrown away.
test("a build delivers although another build saved its speaking rate meanwhile", t => {
  const f = scene(t, `
    const start = child.spawn;
    child.spawn = (cmd, args, options) => {
      if (args.includes("-nostats")) fs.writeFileSync("rates.json", '{"other":3.1}');
      return start(cmd, args, options);
    };`);
  succeeds(f.run("build", ["--target", "0"], long), /verified: /);
  assert.equal(f.read("animatic.mp4"), "video");
  const rates = JSON.parse(f.read("rates.json"));
  assert.equal(rates.other, 3.1);
  assert.equal(rates[rateKey], 0.091);
  clean(f);
});

// Job: trap: DYD-3714, an estimate that cannot be saved must not cost the video.
test("a build delivers although its speaking rate cannot be saved", t => {
  const f = scene(t, `
    const move = fs.renameSync;
    fs.renameSync = (src, dest) => {
      if (path.basename(dest) === "rates.json") throw Error("read-only cache");
      move(src, dest);
    };`);
  const before = f.read("rates.json");
  succeeds(f.run("build", ["--target", "0"], long), /speaking rate not saved: read-only cache/);
  assert.equal(f.read("animatic.mp4"), "video");
  assert.equal(f.read("rates.json"), before);
  clean(f);
});

// Job: trap: DYD-3715, a stopped run threw away paid narration and left a hidden folder.
test("a stopped run keeps finished narration and leaves no scratch folder", { skip: process.platform === "win32" }, t => {
  const f = scene(t, `
    const start = child.spawn;
    child.spawn = (cmd, args, options) => {
      const proc = start(cmd, args, options);
      if (!cmd.startsWith("synthesize ") || !process.env.STOP) return proc;
      proc.stdin.end = text => {
        if (text !== "Second") return;
        proc.emit = () => false;
        let sent = false;
        setInterval(() => {
          if (sent || !fs.readdirSync("build/voice").some(name => name.endsWith(".wav"))) return;
          sent = true;
          process.kill(process.pid, "SIGTERM");
        }, 5);
      };
      return proc;
    };`);
  f.put("story.json", JSON.stringify(["First", "Second"].map(say => ({ image: "art.png", say }))));
  const command = ["--tts-command", "synthesize {out}"];
  assert.equal(f.run("speak", command, { STOP: "1" }).status, 143);
  assert.equal(fs.readdirSync(f.file("build/voice")).length, 1);
  clean(f);
  succeeds(f.run("speak", command), /voiced 1 line \(1 cached\)/);
});

// Job: trap: DYD-3717, the documented screenshot recipe failed on a fresh work folder.
for (const [verb, args] of [["screenshot", ["http://localhost:3000/orders", "-o", "new/frames/05.png"]], ["say", ["-o", "new/frames/line.wav"]]]) {
  test(verb + " creates its missing output folder only for a finished file", t => {
    const f = scene(t);
    const pw = "node_modules/playwright/index.js";
    f.put(pw, f.read(pw).replace('fail("navigate");', 'if (process.env.NO_PAGE) throw Error("no page");'));
    const failed = verb === "say" ? { LOSE_WEIGHTS: "1" } : { NO_PAGE: "1" };
    const outcome = f.run(verb, args, { SYNTH_OK: "1", ...failed });
    assert.notEqual(outcome.status, 0, outcome.output);
    assert.ok(!fs.existsSync(f.file("new")));
    if (verb === "say") fs.renameSync(f.file("lost"), f.file("models/onnx-community/Kokoro-82M-v1.0-ONNX/onnx/model_quantized.onnx"));
    succeeds(f.run(verb, args, { SYNTH_OK: "1" }), /05\.png|line\.wav/);
    assert.ok(fs.existsSync(f.file(args.at(-1))));
    clean(f);
  });
}

// Job: trap: DYD-3716, voice commands the shell runs were reported as unavailable.
test("voice checks read a command's program as the shell does", t => {
  const f = scene(t, `
    const invoke = child.spawnSync;
    child.spawnSync = (command, args, options) => {
      if (!["sh", "where"].includes(command)) return invoke(command, args, options);
      const bin = args.at(-1);
      return { status: !bin.includes("/") || fs.existsSync(bin) ? 0 : 1 };
    };`);
  f.put("voices/speak.sh", "");
  f.put("voices/line.onnx", "voice");
  const env = { HOME: f.file("."), USERPROFILE: f.file("."), VOICES: f.file("voices") };
  const check = command => f.run("check", ["--tts-command", command], env);
  for (const command of ["~/voices/speak.sh {out}", "$HOME/voices/speak.sh {out}", '"${VOICES}/speak.sh" {out}',
    "LANG=C ~/voices/speak.sh {out}", "A='b c' B=\"d e\" $VOICES/speak.sh {out}", "piper --model $HOME/voices/line.onnx --output_file {out}.wav"]) {
    succeeds(check(command), /Ready/);
  }
  for (const command of ["~/voices/absent.sh {out}", "LANG=C $HOME/absent.sh {out}"]) stopped(check(command), /voice command unavailable/);
  for (const command of ["LANG=C npx some-voice {out}", "A='b c' uvx some-voice {out}"]) stopped(check(command), /installer/);
  stopped(check("piper --model $HOME/absent.onnx --output_file {out}.wav"), /local --model file/);
  assert.equal(f.actions(), "");
});
