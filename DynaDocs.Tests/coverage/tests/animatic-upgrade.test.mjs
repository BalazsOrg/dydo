import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import fs from "node:fs";
import { test } from "node:test";
import { approval, fixture, model, stopped, succeeds, weights } from "./animatic-fixture.mjs";
import { earlier } from "./animatic-record.mjs";

const command = ["--tts-command", "synthesize {out}", "--target", "0"];
const noTarget = ["--target", "0"];
const voice = "node_modules/kokoro-js/voices/af_heart.bin";
const dist = "node_modules/shiki/dist/index.mjs";

function wave(bytes) {
  const b = Buffer.alloc(44 + bytes, 17);
  b.write("RIFF");
  b.writeUInt32LE(36 + bytes, 4);
  b.write("WAVEfmt ", 8);
  b.writeUInt32LE(16, 16);
  b.writeUInt16LE(1, 20);
  b.writeUInt16LE(1, 22);
  b.writeUInt32LE(48000, 24);
  b.writeUInt32LE(96000, 28);
  b.writeUInt16LE(2, 32);
  b.writeUInt16LE(16, 34);
  b.write("data", 36);
  b.writeUInt32LE(bytes, 40);
  return b;
}

function project(t, entries, extra = "") {
  const f = fixture(t);
  f.put("art.png", "art");
  f.put("story.json", JSON.stringify(entries.map((entry, i) => {
    f.put("build/" + String(i + 1).padStart(2, "0") + ".png", "frame");
    return entry.frame ? entry : { image: "art.png", ...entry };
  })));
  f.put("tools.mjs", f.read("tools.mjs") + `
    globalThis.setTimeout = cb => setImmediate(cb);
    const start = child.spawn;
    function fail(proc) {
      const emit = proc.emit.bind(proc);
      proc.emit = (event, ...values) => event === "close" ? emit(event, 1) : emit(event, ...values);
    }
    ${extra}
    syncBuiltinESMExports();
  `);
  f.put("animatic.mp4", "previous");
  f.put("build/timeline.json", "prior");
  return earlier(f, "animatic.mp4", "build/timeline.json", ...Object.keys(entries).map(i => "build/" + String(Number(i) + 1).padStart(2, "0") + ".png"));
}

function preserved(f) {
  assert.equal(f.read("animatic.mp4"), "previous");
  assert.equal(f.read("build/timeline.json"), "prior");
  assert.equal(f.actions(), "");
}

// Job: trap: DYD-2925, older commands cached playable fragments even after failure.
for (const verb of ["stitch", "speak"]) {
  test("upgrade custom take before " + verb, t => {
    const f = project(t, [{ say: "Hello" }]);
    const hash = createHash("sha1").update("cmd:synthesize {out}\nHello").digest("hex").slice(0, 16);
    const old = "build/voice/" + hash + ".wav";
    f.put(old, wave(16));
    if (verb === "stitch") stopped(f.run(verb, command), /speak/i);
    else {
      succeeds(f.run(verb, command, { WPS: "20" }), /voiced 1 line/);
      succeeds(f.run(verb, command), /0 lines.*1 cached/);
      succeeds(f.run("stitch", command), /1\.3s/);
    }
    assert.deepEqual(fs.readFileSync(f.file(old)), wave(16));
    assert.equal(f.actions(), "");
    if (verb === "stitch") preserved(f);
  });
}

// Job: trap: DYD-2926, a PowerShell method error can leave playable bytes and exit zero.
for (const terminal of [false, true]) {
  test("upgrade SAPI method error " + (terminal ? "exhaustion" : "retry"), t => {
    const f = project(t, [{ say: "First" }, { say: "Second" }], String.raw`
      child.spawn = (cmd, args, options) => {
        const proc = start(cmd, args, options);
        if (!cmd.startsWith("powershell")) return proc;
        const script = args.at(-1);
        const list = script.match(/ReadAllText\('([^']+)'/)[1];
        const jobs = JSON.parse(fs.readFileSync(list));
        fs.appendFileSync("batches", String(jobs.length));
        const broken = process.env.TERMINAL || fs.readFileSync("batches", "utf8") === "2";
        const stop = /\$ErrorActionPreference\s*=\s*['"]Stop['"]/i;
        const abort = stop.test(script.split("$s.Speak(")[0]) && script.includes("$s.Speak(");
        if (broken && abort) fail(proc);
        else fs.copyFileSync(jobs[0].out, jobs[1].out);
        return proc;
      };
    `);
    const result = f.run("speak", ["--engine", "sapi"], { TERMINAL: terminal ? "1" : "" });
    if (terminal) {
      stopped(result, /failed 4 times/);
      assert.deepEqual(fs.readdirSync(f.file("build/voice")), []);
    } else succeeds(result, /voiced 2 lines/);
    assert.equal(f.read("batches"), terminal ? "2222" : "22");
    preserved(f);
  });
}

// Job: trap: DYD-2927, a duplicate writer could replace another moment's good take.
for (const terminal of [false, true]) {
  test("upgrade repeated line with " + (terminal ? "failed" : "retried") + " peer", t => {
    const f = project(t, [{ say: "Same" }, { say: "Same" }, { say: "Other" }], `
      child.spawn = (cmd, args, options) => {
        const proc = start(cmd, args, options);
        if (cmd.startsWith("synthesize ")) {
          proc.stdin.end = text => {
            fs.appendFileSync(text, "x");
            if (text === "Other" && (process.env.TERMINAL || fs.readFileSync(text, "utf8") === "x")) fail(proc);
          };
        }
        return proc;
      };
    `);
    const result = f.run("speak", command, { TERMINAL: terminal ? "1" : "" });
    assert.equal(f.read("Same"), "x");
    assert.equal(f.read("Other"), terminal ? "xxxx" : "xx");
    if (terminal) {
      stopped(result, /failed 4 times/);
      assert.equal(fs.readdirSync(f.file("build/voice")).length, 1);
      preserved(f);
    } else {
      succeeds(result, /voiced/);
      succeeds(f.run("speak", command), /voiced 0/);
      succeeds(f.run("stitch", command), /3 moments/);
      assert.equal(f.read("Same"), "x");
    }
    assert.equal(f.actions(), "");
  });
}

function decoding(t, entries) {
  const f = project(t, entries, `
    child.spawn = (cmd, args, options) => {
      const proc = start(cmd, args, options);
      if (!args.includes("pcm_s16le")) return proc;
      if (process.env.EMPTY) fs.copyFileSync("empty.wav", args.at(-1));
      if (process.env.DECODE && args.includes("-xerror")) fail(proc);
      proc.stderr = new EventEmitter();
      process.nextTick(() => proc.stderr.emit("data", process.env.DECODE ? "Error while decoding" : "layout inferred"));
      return proc;
    };
  `);
  f.put("empty.wav", wave(0));
  f.put("peer.wav", wave(96000));
  f.put("source.mp3", "encoded");
  return f;
}

// Job: trap: DYD-2928, an audible peer masks a requested empty recording.
for (const verb of ["build", "stitch"]) {
  for (const audio of ["empty.wav", "source.mp3"]) {
    test("upgrade empty " + audio + " in " + verb, t => {
      const f = decoding(t, [{ audio, note: "recording" }, { audio: "peer.wav" }, { seconds: 1 }]);
      stopped(f.run(verb, noTarget, { EMPTY: "1" }), /entry 1.*(empty|audio|sample)/i);
      preserved(f);
      f.put("empty.wav", wave(96000));
      succeeds(f.run(verb, noTarget, { WPS: "20", EXPECT_FRAMES: "108" }), /3 moments/);
      assert.equal(f.read("animatic.mp4"), "video");
    });
  }
}

// Job: trap: DYD-2934, decoding can return a complete short prefix after an error.
for (const verb of ["say", "stitch"]) {
  test("upgrade decoding error in " + verb, t => {
    const f = decoding(t, [{ audio: "source.mp3" }]);
    f.put("sample.wav", "previous");
    stopped(f.run(verb, command, { DECODE: "1" }), /ffmpeg|failed/i);
    preserved(f);
    assert.equal(f.read("sample.wav"), "previous");
    succeeds(f.run(verb, command), /sample.wav|moments/);
  });
}

// Job: trap: DYD-2929, a pre-upgrade rate included a long hold for each short phrase.
test("upgrade legacy rate cannot veto new measured speech", t => {
  const f = project(t, [{ say: "word ".repeat(50) }]);
  const old = '{"kokoro:af_heart":0.426,"other":2.5}';
  f.put("rates.json", old);
  const target = ["--target", "30"];
  succeeds(f.run("build", target, { SYNTH_OK: "1", WPS: String(20 / 15), EXPECT_FRAMES: "459" }), /15\.3s/);
  assert.equal(f.read("rates.json"), old);
  f.put("story.json", JSON.stringify([{ image: "art.png", say: "more ".repeat(50) }]));
  const over = f.run("build", target, { SYNTH_OK: "1", WPS: "0.5" });
  assert.equal(over.status, 2, over.output);
  assert.match(over.output, /from the recorded audio/);
  succeeds(f.run("build", noTarget, { EXPECT_FRAMES: "1209" }), /40\.3s/);
  assert.equal(JSON.parse(f.read("rates.json")).other, 2.5);
  succeeds(f.run("estimate", ["story.json"]), /1\.25 words\/s .*measured/);
  assert.equal(f.actions(), "");
});

function code(t, path) {
  const f = project(t, [{ frame: { type: "code", path, src: "source" }, seconds: 1 }]);
  f.put("source", "<tag> & value");
  return f;
}

// Job: trap: DYD-2936, the renderer reads the source after checking the language
// and immediately before its own import. Switch the alias at that exact point.
for (const verb of ["build", "render"]) {
  for (const hooks of ["current", "legacy"]) {
    test("upgrade handoff to " + verb + " with " + hooks + " hooks", t => {
      const f = code(t, "sample.js");
      const selected = dist + ".selected.mjs";
      f.put("other.mjs", 'import fs from "node:fs"; fs.writeFileSync("entered","yes");\n' +
        f.read(dist).replace("#abc123", "#badbad"));
      fs.renameSync(f.file(dist), f.file(selected));
      fs.symlinkSync(f.file(selected), f.file(dist));
      f.put("tools.mjs", f.read("tools.mjs") + `
        import Module from "node:module";
        if (process.env.LEGACY) Module.registerHooks = undefined;
        const read = fs.readFileSync;
        fs.readFileSync = (file, ...rest) => {
          if (file === path.resolve("source") && !fs.existsSync("switched")) {
            fs.renameSync("${dist}", "switched");
            fs.symlinkSync(path.resolve("other.mjs"), "${dist}");
          }
          return read(file, ...rest);
        };
        syncBuiltinESMExports();
      `);
      const result = f.run(verb, noTarget, { EXPECT_FRAMES: "30", LEGACY: hooks === "legacy" ? "1" : "" });
      assert.ok(fs.existsSync(f.file("switched")), result.output);
      assert.ok(!fs.existsSync(f.file("entered")), "the replacement entry ran");
      succeeds(result, /rendered/);
      assert.match(f.read("page.html"), /#abc123/);
      assert.doesNotMatch(f.read("page.html"), /#badbad/);
      assert.equal(f.actions(), "");
    });
  }
}

// Job: trap: DYD-2937, the model's voice listing survives loss of its local table
// during the final in-place load. The old bundle must still be available then.
test("upgrade handoff keeps the previous model through final voice verification", t => {
  const f = fixture(t);
  const entry = "node_modules/kokoro-js/dist/kokoro.cjs";
  f.put(entry, f.read(entry).replace("return { voices:", `
    if (process.env.LOSE_FINAL_VOICE && current === "restored" && env.cacheDir === path.resolve("models")) {
      fs.renameSync("${voice}", "lost-voice");
    }
    return { voices:`));
  const configs = ["config", "tokenizer", "tokenizer_config"].map(name => model + "/" + name + ".json");
  for (const file of configs) f.put(file, "previous " + file);
  f.put(model + "/notes", "unrelated");
  f.put(weights, "corrupt");
  const args = approval(f.run, /model/i);
  stopped(f.run("setup"), /approval/i);
  assert.equal(f.actions(), "");
  stopped(f.run("setup", args, { LOSE_FINAL_VOICE: "1" }), /af_heart/);
  assert.ok(fs.existsSync(f.file("lost-voice")));
  assert.equal(f.read(weights), "corrupt");
  for (const file of configs) assert.equal(f.read(file), "previous " + file);
  assert.equal(f.read(model + "/notes"), "unrelated");
  assert.equal(f.actions(), "download ");
  stopped(f.run("check"), /af_heart/);
  fs.renameSync(f.file("lost-voice"), f.file(voice));
  succeeds(f.run("setup", approval(f.run, /model/i)), /step complete/);
  assert.equal(f.read(weights), "restored");
  for (const file of configs) assert.equal(f.read(file), "{}");
  assert.equal(f.read(model + "/notes"), "unrelated");
  succeeds(f.run("check"), /Ready/);
  assert.equal(f.actions(), "download download ");
});

// Job: trap: DYD-2930, inferred unknown extensions still have an escaped plain rendering.
test("upgrade Shiki distinguishes unknown extensions from damaged languages", t => {
  const f = code(t, "Directory.Build.props");
  f.put(dist, 'export const bundledLanguages = { js: true, python: true };\n' +
    f.read(dist).replace("async loadLanguage() {}", 'async loadLanguage(lang) { if (lang !== "js") throw Error("language unavailable"); }'));
  succeeds(f.run("build", noTarget, { EXPECT_FRAMES: "30" }), /1 moments/);
  assert.match(f.read("page.html"), /&lt;tag&gt; &amp; value/);
  f.put("story.json", f.read("story.json").replace("Directory.Build.props", "test.py"));
  stopped(f.run("build", noTarget), /Shiki.*python/i);
  assert.equal(f.actions(), "");
});

// Job: trap: DYD-2931, an out-of-project renderer entry could execute during its own check.
for (const verb of ["check", "build", "render"]) {
  test("upgrade Shiki redirected entry before " + verb, t => {
    const f = code(t, "example.js");
    f.put("outside.mjs", 'import fs from "node:fs"; fs.writeFileSync("entered", "yes");\n' + f.read(dist));
    f.hide(dist);
    fs.symlinkSync(f.file("outside.mjs"), f.file(dist));
    const result = f.run(verb, noTarget);
    assert.ok(!fs.existsSync(f.file("entered")), result.output);
    if (verb === "render") {
      succeeds(result, /WARN.*Shiki/i);
      assert.match(f.read("page.html"), /&lt;tag&gt; &amp; value/);
      assert.doesNotMatch(f.read("page.html"), /#abc123/);
    } else stopped(result, /shiki/i);
    preserved(f);
  });
}

// Job: trap: DYD-2932, neither the voice name nor a nonempty file proves usable styles.
for (const defect of ["byte", "short", "nonfinite", "zero", "lost"]) {
  test("upgrade local Kokoro voice " + defect, t => {
    const f = project(t, [{ say: "Hello" }]);
    if (defect === "lost") {
      const entry = "node_modules/kokoro-js/dist/kokoro.cjs";
      f.put(entry, f.read(entry).replace("const current =", 'if (fs.existsSync("' + voice + '")) fs.renameSync("' + voice + '", "lost"); const current ='));
    } else {
      const sizes = { byte: 1, short: 1024 };
      const data = Buffer.alloc(sizes[defect] ?? 510 * 1024, 17);
      if (defect === "nonfinite") data.writeFloatLE(NaN, data.length - 4);
      if (defect === "zero") data.fill(0, data.length - 1024);
      f.put(voice, data);
    }
    stopped(f.run("check"), /af_heart/);
    for (const verb of ["say", "speak", "build"]) stopped(f.run(verb), /af_heart/);
    succeeds(f.run("check", ["--voice", "af_bella"]), /Ready/);
    preserved(f);
  });
}

// Job: trap: DYD-2932, the selected style table can disappear after readiness.
test("upgrade local Kokoro voice lost between lines", t => {
  const f = project(t, [{ say: "First" }, { say: "Next" }]);
  const entry = "node_modules/kokoro-js/dist/kokoro.cjs";
  f.put(entry, f.read(entry).replace("generate() {", `generate(text, {voice}) {
    if (voice === "af_heart") {
      if (text === "First") fs.renameSync("${voice}", "lost");
      else fs.appendFileSync("actions", "missing voice used ");
    }`));
  const env = { SYNTH_OK: "1" };
  succeeds(f.run("check"), /Ready/);
  stopped(f.run("build", noTarget, env), /af_heart/);
  assert.equal(fs.readdirSync(f.file("build/voice")).length, 1);
  preserved(f);
  succeeds(f.run("build", [...noTarget, "--voice", "af_bella"], env), /voiced 2 lines/);
  assert.equal(f.actions(), "");
});

// Job: trap: DYD-2932, an entry at the package root must not borrow a sibling voice table.
test("upgrade local Kokoro voice cannot come from a sibling package", t => {
  const f = fixture(t);
  const root = "node_modules/kokoro-js/";
  f.put(root + "package.json", '{"main":"index.js"}');
  f.put(root + "index.js", f.read(root + "dist/kokoro.cjs"));
  f.hide(voice);
  f.put("node_modules/voices/af_heart.bin", Buffer.alloc(510 * 1024, 17));
  stopped(f.run("check"), /af_heart|kokoro-js/);
  assert.equal(f.actions(), "");
});
