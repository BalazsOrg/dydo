import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { test } from "node:test";
import { pathToFileURL } from "node:url";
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
    const link = fs.linkSync;
    fs.linkSync = (src, dest) => {
      if (path.basename(path.dirname(dest)) === "rates" && !process.env.NESTED) {
        const other = child.nested([process.argv[1], "build", "story.json", "--target", "0", "--engine", "kokoro", "--voice", "af_bella", "-o", "other.mp4", "--sheet", "other.png"]);
        if (other.status !== 0) throw Error(other.stdout + other.stderr);
      }
      link(src, dest);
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
for (const step of ["mkdtempSync", "copyFileSync", "rmSync"]) {
  test("a build delivers although saving its speaking rate fails at " + step, t => {
    const f = scene(t, `
      fs.linkSync = () => { throw Object.assign(Error("no hard links"), { code: "EPERM" }); };
      const call = fs.${step};
      fs.${step} = (...args) => {
        if (args.some(arg => typeof arg === "string" && arg.includes(path.sep + "rates" + path.sep))) throw Error("read-only cache");
        return call(...args);
      };`);
    succeeds(f.run("build", ["--target", "0"], long), /speaking rate not saved cleanly: read-only cache/);
    assert.equal(f.read("animatic.mp4"), "video");
  });
}

function occupied(t, extra = "") {
  const f = scene(t, extra);
  succeeds(f.run("speak", [], long), /voiced 1 line/);
  const take = "build/voice/" + fs.readdirSync(f.file("build/voice"))[0];
  f.put(take, "original recording");
  f.put("frame.html", '<audio src="' + take + '"></audio>');
  f.put("story.json", JSON.stringify([{ html: "frame.html", say: "A line", seconds: 22 }]));
  return { f, take };
}

// Job: trap: DYD-3728, a new take replaced a file a page was using, on a full build and on an over-long plan.
for (const [target, status] of [["0", 0], ["10", 2]]) {
  test("a new take goes beside a file at its path with target " + target, t => {
    const { f, take } = occupied(t);
    const result = f.run("build", ["--target", target], long);
    assert.equal(result.status, status, result.output);
    assert.equal(f.read(take), "original recording");
    succeeds(f.run("speak", [], long), /voiced 0 lines \(1 cached\)/);
    clean(f);
  });
}

// Job: trap: DYD-3715, voicing a damaged take again was lost, and paid for again, when the build failed later.
test("a line voiced again survives a later failure", t => {
  const { f } = occupied(t);
  stopped(f.run("build", ["--target", "0"], { ...long, SHEET_FAIL: "capture" }), /sheet failed capture/);
  succeeds(f.run("speak", [], long), /voiced 0 lines \(1 cached\)/);
  clean(f);
});

// Job: trap: DYD-3728, a file that arrived between the check and the write was replaced.
for (const links of [true, false]) {
  test("a take never replaces a file that has just arrived, " + (links ? "with" : "without") + " hard links", t => {
    const f = scene(t, `
      const link = fs.linkSync, copy = fs.copyFileSync;
      const arrive = file => { if (!fs.existsSync("arrived")) { fs.writeFileSync("arrived", file); fs.writeFileSync(file, "original recording"); } };
      fs.linkSync = (from, to) => {
        if (!process.env.LINKS) throw Object.assign(Error("no hard links"), { code: "EPERM" });
        arrive(to);
        link(from, to);
      };
      fs.copyFileSync = (from, to, mode) => {
        if (mode === fs.constants.COPYFILE_EXCL) arrive(to);
        copy(from, to, mode);
      };`);
    succeeds(f.run("speak", [], { ...long, LINKS: links ? "1" : "" }), /voiced 1 line/);
    assert.equal(f.read("arrived").endsWith(".wav"), true);
    assert.equal(fs.readFileSync(f.read("arrived"), "utf8"), "original recording");
    succeeds(f.run("speak", [], long), /voiced 0 lines \(1 cached\)/);
    clean(f);
  });
}

// Job: trap: DYD-3715, a full disk must not send a finished paid line to the voice again.
test("a take that cannot be saved stops the run without another call", t => {
  const f = scene(t, `
    const start = child.spawn;
    child.spawn = (cmd, args, options) => {
      if (cmd.startsWith("synthesize ")) fs.appendFileSync("calls", "x");
      return start(cmd, args, options);
    };
    fs.linkSync = fs.copyFileSync = () => { throw Object.assign(Error("disk full"), { code: "ENOSPC" }); };`);
  stopped(f.run("speak", ["--tts-command", "synthesize {out}"]), /entry 1: cannot save its narration: disk full/);
  assert.equal(f.read("calls"), "x");
  clean(f);
});

// Job: trap: DYD-3734, optional rate storage stopped a ready build.
test("a build delivers and leaves an unusable rate folder alone", t => {
  const f = scene(t);
  f.put("rates", "existing");
  succeeds(f.run("build", ["--target", "0"], long), /speaking rate not saved cleanly/);
  assert.equal(f.read("animatic.mp4"), "video");
  assert.equal(f.read("rates"), "existing");
  clean(f);
});

const rateName = "rates/949a6ca50b144c0d";

// Job: trap: DYD-3744, saving a rate replaced a file the storyboard shows, or one that had just arrived.
for (const arrival of ["before", "during"]) {
  test("a rate never replaces a file that arrived " + arrival + " the build", t => {
    const f = scene(t, `
      const link = fs.linkSync;
      fs.linkSync = (from, to) => {
        if (path.basename(to) === "949a6ca50b144c0d.json" && process.env.ARRIVE) fs.writeFileSync(to, "original", { flag: "wx" });
        link(from, to);
      };`);
    const original = arrival === "before" ? '{"kokoro:af_heart":3,"notes":"original"}' : "original";
    if (arrival === "before") {
      f.put(rateName + ".json", original);
      f.put("story.json", JSON.stringify([{ frame: { type: "code", path: rateName + ".json", src: rateName + ".json", lang: "json" }, say: "A line", seconds: 22 }]));
    }
    succeeds(f.run("build", ["--target", "0"], { ...long, ARRIVE: arrival === "during" ? "1" : "" }), /verified: /);
    assert.equal(f.read(rateName + ".json"), original);
    assert.equal(JSON.parse(f.read(rateName + "-2.json"))[rateKey], 0.091);
    clean(f);
  });
}

// Job: contract: animatic/SKILL.md, the rate is the average of up to eight measurements, none of them replaced.
test("the estimate averages the measurements and a ninth is not kept", t => {
  const f = scene(t);
  const file = n => rateName + (n > 1 ? "-" + n : "") + ".json";
  f.put(file(1), JSON.stringify({ [rateKey]: 2 }));
  f.put(file(2), "damaged");
  for (const n of [3, 4, 5, 6, 7, 8]) f.put(file(n), JSON.stringify({ [rateKey]: 4 }));
  succeeds(f.run("estimate", ["story.json"]), /3\.71 words\/s \(measured/);
  const before = [1, 2, 3, 4, 5, 6, 7, 8].map(n => f.read(file(n)));
  const result = f.run("build", ["--target", "0"], long);
  succeeds(result, /verified: /);
  assert.doesNotMatch(result.output, /not saved/);
  assert.deepEqual([1, 2, 3, 4, 5, 6, 7, 8].map(n => f.read(file(n))), before);
  assert.equal(fs.readdirSync(f.file("rates")).length, 8);
});

// Job: trap: DYD-3747, removing the damaged original hid the line voiced again, and it was voiced a third time.
test("a line voiced again is reused after the damaged one is removed", t => {
  const { f, take } = occupied(t);
  succeeds(f.run("speak", [], long), /voiced 1 line \(0 cached\)/);
  fs.unlinkSync(f.file(take));
  succeeds(f.run("speak", [], long), /voiced 0 lines \(1 cached\)/);
  succeeds(f.run("build", ["--target", "0"], long), /voiced 0 lines \(1 cached\)/);
  succeeds(f.run("stitch", [], long), /1 moments/);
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

// Job: trap: DYD-3862, Kokoro's phonemizer rethrows every uncaught error, which printed its code and skipped the cleanup.
for (const [origin, cause] of [["command", "ffprobe refused the video"], ["page event", "page crashed"], ["string", "plain words"], ["library", "odd error"]]) {
  test("a Kokoro build that fails in a " + origin + " prints its cause and leaves nothing behind", t => {
    const f = scene(t, `
      if (process.env.ORIGIN === "command") child.execFileSync = () => { throw Error("ffprobe refused the video"); };
      if (process.env.ORIGIN === "string") child.execFileSync = () => { throw "plain words"; };
      if (process.env.ORIGIN === "library") child.execFileSync = () => { throw Object.assign(Error("odd error"), { errors: { field: "wrong" } }); };`);
    const kokoro = "node_modules/kokoro-js/dist/kokoro.cjs";
    f.put(kokoro, f.read(kokoro) + `
      process.on("uncaughtException", error => { throw error; }); process.on("unhandledRejection", error => { throw error; }); /* ${"library ".repeat(1000)} */`);
    const pw = "node_modules/playwright/index.js";
    f.put(pw, f.read(pw).replace("on() {}", 'on(event, fn) { if (event === "request" && process.env.ORIGIN === "page event") setImmediate(() => fn({ url() { throw Error("page crashed"); } })); }'));
    const result = f.run("build", ["--target", "0", "-o", "new/movie.mp4"], { ...long, ORIGIN: origin });
    stopped(result, new RegExp("^animatic: " + cause, "m"));
    assert.doesNotMatch(result.output, /library library/);
    assert.ok(!fs.existsSync(f.file("new")));
    clean(f);
  });
}

// Job: trap: DYD-3862, a rollback that fails names the folder to inspect and every cause.
test("a failed rollback prints its causes", t => {
  const f = scene(t, `
    const move = fs.renameSync;
    fs.renameSync = (src, dest) => {
      if (path.basename(dest) === "timeline.json") throw Error("disk full");
      if (path.basename(path.dirname(src)) === "previous") throw Error("folder locked");
      move(src, dest);
    };`);
  f.put("animatic.mp4", "previous movie");
  f.put("sheet.png", "previous sheet");
  const result = f.run("build", ["--target", "0"], long);
  stopped(result, /^animatic: Rollback incomplete\. Inspect /m);
  assert.match(result.output, /disk full/);
  assert.match(result.output, /folder locked/);
});

// Job: trap: DYD-3862 and DYD-3897, a voice that failed while the sheet was drawn left the sheet's folder in the
// temporary directory, and a folder that could not be removed kept every other one from being removed.
for (const locked of ["", "sheet", "voice"]) {
  test("a failed voice leaves no " + (locked ? "other folder when the " + locked + " folder is locked" : "temporary folder of another stage"), t => {
    const f = scene(t, `
      globalThis.setTimeout = cb => setImmediate(cb);
      const start = child.spawn;
      child.spawn = (cmd, args, options) => {
        if (cmd.startsWith("synthesize ") && !fs.existsSync("drawing")) throw Error("the sheet is not open yet");
        return start(cmd.startsWith("synthesize ") ? "unavailable voice" : cmd, args, options);
      };
      const remove = fs.rmSync;
      fs.rmSync = (dir, options) => {
        const kinds = { sheet: process.env.TMPDIR, voice: path.resolve("build/voice") };
        if (fs.existsSync("drawing") && path.dirname(dir) === kinds[process.env.LOCKED]) throw Object.assign(Error("busy"), { code: "EBUSY" });
        remove(dir, options);
      };`);
    const pw = "node_modules/playwright/index.js";
    f.put(pw, f.read(pw).replace('fail("navigate");', 'if (sheet) { fs.writeFileSync("drawing", ""); await new Promise(() => setInterval(() => {}, 1000)); }'));
    const scratch = f.file("scratch");
    fs.mkdirSync(scratch);
    const env = { TMPDIR: scratch, TMP: scratch, TEMP: scratch, LOCKED: locked };
    stopped(f.run("build", ["--target", "0", "--tts-command", "synthesize {out}"], env), /the voice failed 4 times/);
    assert.ok(fs.existsSync(f.file("drawing")));
    assert.equal(fs.readdirSync(scratch).length, locked === "sheet" ? 1 : 0);
    const hidden = fs.readdirSync(f.file("."), { recursive: true }).filter(name => path.basename(name).startsWith(".animatic-"));
    assert.deepEqual(hidden.map(name => path.dirname(name)), locked === "voice" ? [path.join("build", "voice")] : []);
  });
}

// Job: trap: DYD-3900, a page that loaded an address naming no local file failed the whole build.
test("a page may load addresses that name no local file, and a loaded output still collides", t => {
  const f = scene(t);
  f.put("frame.html", "page");
  f.put("story.json", JSON.stringify([{ html: "frame.html", seconds: 1 }]));
  const pw = "node_modules/playwright/index.js";
  f.put(pw, f.read(pw).replace("on() {}", "on(event, fn) { this[event] = fn; }").replace('fail("navigate");',
    'for (const url of JSON.parse(process.env.LOADS)) this.request?.({ url: () => url });'));
  const local = path.sep === "/" ? "" : "/C:";
  const strange = ["file://cdn.example/x.js", "file://" + local + "/a%2Fb.png", "https://cdn.example/x.js", "data:text/plain,x"];
  const env = { EXPECT_FRAMES: "30" };
  succeeds(f.run("build", ["--target", "0"], { ...env, LOADS: JSON.stringify(strange) }), /verified: /);
  const before = f.read("animatic.mp4");
  const output = pathToFileURL(f.file("animatic.mp4")).href;
  stopped(f.run("build", ["--target", "0"], { ...env, LOADS: JSON.stringify([...strange, output]) }), /Output collision/);
  assert.equal(f.read("animatic.mp4"), before);
  clean(f);
});
