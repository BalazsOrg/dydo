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
  assert.deepEqual(tree.filter(name => name.startsWith(".animatic-") || name.startsWith(".saving-")), []);
  assert.equal(f.actions(), "");
}

// Job: trap: DYD-3714 and DYD-3724, builds that finished together lost a video or the other voice's rate.
test("builds with different voices that save together keep both videos and both rates", t => {
  const f = scene(t, `
    const move = fs.renameSync;
    fs.renameSync = (src, dest) => {
      if (path.basename(path.dirname(dest)) === "rates" && !process.env.NESTED) {
        const other = child.nested([process.argv[1], "build", "story.json", "--target", "0", "--engine", "kokoro", "--voice", "af_bella", "-o", "other.mp4", "--sheet", "other.png"]);
        if (other.status !== 0) throw Error(other.stdout + other.stderr);
      }
      move(src, dest);
    };`);
  f.put("tools.mjs", f.read("tools.mjs").replace("    child.spawnSync = (command", `    const real = child.spawnSync;
    child.nested = args => real(process.execPath, ["--import", "./tools.mjs", ...args], { encoding: "utf8", env: { ...process.env, NESTED: "1" } });
    child.spawnSync = (command`));
  succeeds(f.run("build", ["--target", "0"], long), /verified: /);
  assert.equal(f.read("animatic.mp4"), "video");
  assert.equal(f.read("other.mp4"), "video");
  assert.deepEqual(f.rates(), { [rateKey]: 0.091, "kokoro:af_bella": 0.091 });
  clean(f);
});

// Job: trap: DYD-3714, an estimate that cannot be saved must not cost the video or the exit code.
for (const step of ["mkdtempSync", "renameSync", "rmSync"]) {
  test("a build delivers although saving its speaking rate fails at " + step, t => {
    const f = scene(t, `
      const call = fs.${step};
      fs.${step} = (...args) => {
        if (args.some(arg => typeof arg === "string" && arg.includes(path.sep + "rates" + path.sep))) throw Error("read-only cache");
        return call(...args);
      };`);
    succeeds(f.run("build", ["--target", "0"], long), /speaking rate not saved cleanly: read-only cache/);
    assert.equal(f.read("animatic.mp4"), "video");
  });
}

// Job: trap: DYD-3728, a take voiced again replaced a file the page was using before the collision check.
test("a new take never replaces a file a page uses", t => {
  const f = scene(t);
  succeeds(f.run("speak", [], long), /voiced 1 line/);
  const take = "build/voice/" + fs.readdirSync(f.file("build/voice"))[0];
  f.put(take, "original recording");
  f.put("frame.html", "page");
  f.put("story.json", JSON.stringify([{ html: "frame.html", say: "A line", seconds: 22 }]));
  const pw = "node_modules/playwright/index.js";
  f.put(pw, f.read(pw).replace("on() {}", "on(event, fn) { this[event] = fn; }").replace('fail("navigate");',
    'this.request?.({ url: () => require("node:url").pathToFileURL(path.resolve(' + JSON.stringify(take) + ')).href });'));
  stopped(f.run("build", ["--target", "0"], long), /collision/);
  assert.equal(f.read(take), "original recording");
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
    f.put(pw, f.read(pw).replace('fail("capture");', 'if (process.env.NO_CAPTURE) throw Error("no capture");'));
    const outcome = f.run(verb, args, { NO_CAPTURE: "1" });
    assert.equal(outcome.status, verb === "say" ? 88 : 1, outcome.output);
    assert.ok(!fs.existsSync(f.file("new")));
    succeeds(f.run(verb, args, { SYNTH_OK: "1" }), /05\.png|line\.wav/);
    assert.ok(fs.existsSync(f.file(args.at(-1))));
    clean(f);
  });
}

// Job: trap: DYD-3726, an outer folder was checked before the one inside it was removed.
test("a failed build removes every nested folder it created", t => {
  const f = scene(t, 'child.execFileSync = () => { throw Error("verification failed"); };');
  stopped(f.run("build", ["--target", "0", "--sheet", "new/sheet.png", "-o", "new/sub/movie.mp4"], long), /verification failed/);
  assert.ok(!fs.existsSync(f.file("new")));
  clean(f);
});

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
    "LANG=C ~/voices/speak.sh {out}", "A='b c' B=\"d e\" $VOICES/speak.sh {out}", "piper --model $HOME/voices/line.onnx --output_file {out}.wav",
    'piper --model "$HOME"/voices/line.onnx --output_file {out}.wav', "\"$VOICES\"/'speak'.sh {out}", "piper --model=$HOME/voices/line.onnx|cat"]) {
    succeeds(check(command), /Ready/);
  }
  for (const command of ["~/voices/absent.sh {out}", "LANG=C $HOME/absent.sh {out}", "'$HOME'/voices/speak.sh {out}", '"\\$HOME"/voices/speak.sh {out}']) stopped(check(command), /voice command unavailable/);
  for (const command of ["LANG=C npx some-voice {out}", "A='b c' uvx some-voice {out}", "'n'px some-voice {out}"]) stopped(check(command), /installer/);
  stopped(check("piper --model $HOME/absent.onnx --output_file {out}.wav"), /local --model file/);
  assert.equal(f.actions(), "");
});
