import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { test } from "node:test";
import { approval, fixture, stopped, succeeds } from "./animatic-fixture.mjs";
import { earlier, earlierSample } from "./animatic-record.mjs";

const command = ["--tts-command", "synthesize {out}", "--target", "0"];
const noTarget = ["--target", "0"];
function story(f, entries) {
  f.put("art.png", "art");
  f.put("story.json", JSON.stringify(entries.map(entry => ({ image: "art.png", ...entry }))));
}
function clean(f) {
  assert.equal(f.actions(), "");
  const files = fs.readdirSync(f.file("."), { recursive: true });
  assert.deepEqual(files.filter(file => path.basename(file).startsWith(".animatic-")), []);
}

function converter(t) {
  const f = fixture(t);
  story(f, [{ say: "First" }, { say: "Second" }]);
  f.put("tools.mjs", f.read("tools.mjs") + `
    globalThis.setTimeout = cb => setImmediate(cb);
    // A media probe can report a duration for a readable prefix.
    const probe = child.execFileSync;
    child.execFileSync = (cmd, args, options) => cmd === "ffprobe" && args.includes("format=duration")
      ? "0.001" : probe(cmd, args, options);
    const start = child.spawn;
    const passed = new Set();
    child.spawn = (cmd, args, options) => {
      const proc = start(cmd, args, options);
      if (cmd !== "ffmpeg" || !args.includes("pcm_s16le")) return proc;
      const file = args.at(-1);
      const n = fs.existsSync("conversions") ? fs.readFileSync("conversions", "utf8").length + 1 : 1;
      fs.appendFileSync("conversions", "x");
      if (passed.has(file)) throw Error("repeated good peer");
      const mode = process.env.CONVERSION;
      if ((mode === "retry" && n > 1) || (mode === "peers" && n === 2)) {
        passed.add(file);
        return proc;
      }
      const wav = fs.readFileSync(file);
      if (mode === "short") {
        wav.writeUInt32LE(52, 4);
        fs.writeFileSync(file, wav.subarray(0, 60));
      } else if (mode === "half sample" || mode === "short container") {
        if (mode === "half sample") wav.writeUInt32LE(wav.length - 45, 40);
        else wav.writeUInt32LE(wav.length + 8, 4);
        fs.writeFileSync(file, wav);
      } else {
        const prefix = wav.subarray(0, 60);
        prefix.writeUInt32LE(52, 4);
        prefix.writeUInt32LE(16, 40);
        fs.writeFileSync(file, prefix);
        const emit = proc.emit.bind(proc);
        proc.emit = (event, ...values) => event === "close" ? emit(event, 9) : emit(event, ...values);
      }
      return proc;
    };
    syncBuiltinESMExports();
  `);
  return f;
}

for (const verb of ["say", "speak", "build"]) {
  for (const mode of ["retry", "failure", "short"]) {
    test("trap: DYD-2618, a nonzero converter exit can leave a perfectly readable short WAV. | conversion outcome " + verb + " " + mode, t => {
      const f = converter(t);
      const prior = earlierSample(f);
      const previous = ["sheet.png", "animatic.mp4", "build/timeline.json"];
      for (const output of previous) f.put(output, "previous");
      earlier(f, ...previous);
      const result = f.run(verb, command, { WPS: "20", EXPECT_FRAMES: "78", CONVERSION: mode });
      const lines = verb === "say" ? 1 : 2;
      if (mode === "retry") {
        succeeds(result, /sample.wav|voiced|no warnings/);
        const takes = verb === "say" ? ["sample.wav"] : fs.readdirSync(f.file("build/voice")).map(n => "build/voice/" + n);
        assert.equal(takes.length, lines);
        for (const take of takes) assert.equal(fs.statSync(f.file(take)).size, 96044);
        assert.equal(f.read("conversions").length, lines + 1);
      } else {
        stopped(result, /failed 4 times/);
        assert.deepEqual(fs.readFileSync(f.file("sample.wav")), prior);
        for (const output of previous) assert.equal(f.read(output), "previous");
        if (verb !== "say") assert.deepEqual(fs.readdirSync(f.file("build/voice")), []);
        assert.equal(f.read("conversions").length, lines * 4);
      }
      clean(f);
    });
  }
}

test("trap: DYD-3715, only the failed member of a mixed batch may be voiced again, in this run or the next. | conversion outcome keeps good peers while a line fails repeatedly", t => {
  const f = converter(t);
  const result = f.run("speak", command, { CONVERSION: "peers", WPS: "20" });
  stopped(result, /failed 4 times/);
  assert.equal(f.read("conversions").length, 5);
  assert.equal(fs.readdirSync(f.file("build/voice")).length, 1);
  clean(f);
  succeeds(f.run("speak", command, { CONVERSION: "retry", WPS: "20" }), /voiced 1 line \(1 cached\)/);
  clean(f);
});

for (const mode of ["half sample", "short container"]) {
  test("trap: DYD-2618, a probeable duration cannot validate an incomplete take. | conversion outcome rejects " + mode + " despite a reported duration", t => {
    const f = converter(t);
    const prior = earlierSample(f);
    stopped(f.run("say", command, { WPS: "20", CONVERSION: mode }), /failed 4 times/);
    assert.deepEqual(fs.readFileSync(f.file("sample.wav")), prior);
    assert.equal(f.read("conversions"), "xxxx");
    clean(f);
  });
}

test("trap: DYD-2618, a truncated cache entry must not be stitched as a recording. | conversion outcome rejects a damaged cached take and regenerates just that line", t => {
  const f = fixture(t);
  story(f, [{ say: "First" }, { say: "Second" }]);
  const env = { WPS: "20" };
  succeeds(f.run("speak", command, env), /voiced 2 lines/);
  const [name] = fs.readdirSync(f.file("build/voice"));
  const take = "build/voice/" + name;
  const original = fs.readFileSync(f.file(take));
  f.put(take, original.subarray(0, 60));
  f.put("build/01.png", "one");
  f.put("build/02.png", "two");
  f.put("animatic.mp4", "previous");
  earlier(f, "animatic.mp4");
  stopped(f.run("stitch", command, env), /speech|take/i);
  assert.equal(f.read("animatic.mp4"), "previous");
  succeeds(f.run("speak", command, env), /voiced 1 line .*1 cached/);
  assert.equal(fs.statSync(f.file(take)).size, 60);
  const again = "build/voice/" + name.replace(".wav", "-2.wav");
  assert.ok(fs.readFileSync(f.file(again)).equals(original));
  succeeds(f.run("stitch", command, env), /moments/);
  clean(f);
});

const rate = f => f.rates()["kokoro:af_heart"];
const timed = (seconds, frames) => ({ SYNTH_OK: "1", WPS: String(20 / seconds), EXPECT_FRAMES: String(frames) });

for (const verb of ["build", "stitch"]) {
  test("trap: DYD-2618, five short phrases held for five seconds poisoned the next process's estimate. | measured narration ignores holds before the next " + verb + " session", t => {
    const f = fixture(t);
    story(f, [0, 1, 2, 3, 4].map(i => ({ say: "Hello " + i, seconds: 5 })));
    const env = timed(1, 750);
    if (verb === "stitch") {
      succeeds(f.run("speak", [], env), /voiced/);
      succeeds(f.run("render"), /rendered/);
    }
    succeeds(f.run(verb, noTarget, env), /moments/);
    story(f, [{ say: "word ".repeat(50) }]);
    succeeds(f.run("build", ["--target", "30"], timed(15, 459)), /moments/);
    assert.deepEqual(f.rates(), {});
    clean(f);
  });
}

for (const [label, duration, hold, frames] of [
  ["ordinary", 4.217, undefined, 680], ["trimmed", 5, 2, 300], ["extended", 5, 10, 1500],
]) {
  test("contract: calibration uses the generated PCM before frame rounding, holds and cuts. | measured narration " + label, t => {
    const f = fixture(t);
    story(f, [0, 1, 2, 3, 4].map(i => ({ say: "word ".repeat(9) + i, seconds: hold })));
    succeeds(f.run("build", noTarget, timed(duration, frames)), /moments/);
    assert.equal(rate(f), Number((10 / duration).toFixed(3)));
    clean(f);
  });
}

test("contract: a caller recording is never a measurement of the configured voice. | measured narration excludes recordings", t => {
  const f = fixture(t);
  succeeds(f.run("say", [], timed(22, 0)), /sample.wav/);
  story(f, [{ say: "A recording", audio: "sample.wav", seconds: 24 }]);
  succeeds(f.run("build", noTarget, timed(22, 720)), /moments/);
  assert.deepEqual(f.rates(), {});
  clean(f);
});

function lazy(t, failure) {
  const f = fixture(t);
  const root = "node_modules/shiki/";
  f.put("tools.mjs", f.read("tools.mjs") + '\nimport Module from "node:module"; if (process.env.NO_SYNC) Module.registerHooks = undefined;');
  f.put(root + "package.json", JSON.stringify({ main: "index.js", dependencies: { colors: "*", syntax: "*" } }));
  const dep = root + "node_modules/";
  f.put(dep + "colors/package.json", JSON.stringify({ exports: { ".": { node: { import: "./theme.mjs", require: "./other.cjs" }, default: "./other.cjs" } } }));
  f.put(dep + "colors/other.cjs", "module.exports = true;");
  f.put(dep + "syntax/package.json", JSON.stringify({ exports: { "./js": "./js.mjs", "./python": "./python.mjs" } }));
  f.put(dep + "syntax/other.mjs", "export default true;");
  for (const entry of ["colors/theme.mjs", "syntax/js.mjs", "syntax/python.mjs"]) {
    if (entry !== failure) f.put(dep + entry, "export default true;");
  }
  f.put(root + "dist/index.mjs", `
    export async function createHighlighter({themes}) {
      if (!themes.includes("vitesse-dark")) throw Error("wrong theme");
      await import("colors");
      return {
        loadLanguage: lang => import("syntax/" + lang),
        codeToTokens: (source, {lang}) => ({tokens: [[{content:source, color: lang === "text" ? "plain" : "#abc123"}]]}),
      };
    }
  `);
  f.put("sample.py", "print(42)");
  f.put("story.json", JSON.stringify([{ seconds: 1, frame: { type: "code", path: "sample.py", src: "sample.py" } }]));
  return f;
}

for (const noSync of ["", "1"]) {
  for (const missing of ["colors/theme.mjs", "syntax/js.mjs", "syntax/python.mjs"]) {
    test("trap: DYD-2618, available exports can mask a missing selected branch or language subpath. | lazy highlighting rejects " + missing + (noSync ? " with legacy hooks" : ""), t => {
      const f = lazy(t, missing);
      const env = { NO_SYNC: noSync, EXPECT_FRAMES: "30" };
      stopped(f.run("check", [], env), /shiki/i);
      stopped(f.run("build", [], env), /shiki/i);
      const standalone = f.run("render", [], env);
      succeeds(standalone, /rendered/);
      assert.match(standalone.output, /WARN.*Shiki/i);
      assert.doesNotMatch(f.read("page.html"), /#abc123/);
      assert.equal(f.actions(), "");
      f.put("node_modules/shiki/node_modules/" + missing, "export default true;");
      succeeds(f.run("check", [], env), /Ready/);
      succeeds(f.run("build", [], env), /no warnings/);
      assert.match(f.read("page.html"), /#abc123/);
      clean(f);
    });
  }
}

for (const point of ["theme", "js", "python", "tokens"]) {
  test("trap: lazy code loading can fail even with every declared file present. | lazy highlighting exercises " + point, t => {
    const f = lazy(t);
    const file = "node_modules/shiki/dist/index.mjs";
    const source = f.read(file);
    const broken = {
      theme: source.replace('await import("colors");', 'throw Error("broken theme");'),
      tokens: source.replace('({tokens: [[{content:source, color: lang === "text" ? "plain" : "#abc123"}]]})', '(() => { throw Error("broken tokens"); })()'),
    }[point] ?? source.replace('import("syntax/" + lang)', 'lang === "' + point + '" ? Promise.reject(Error("broken language")) : import("syntax/" + lang)');
    f.put(file, broken);
    if (point !== "python") stopped(f.run("check"), /shiki/i);
    const result = f.run("build", [], { EXPECT_FRAMES: "30" });
    stopped(result, /shiki/i);
    const standalone = f.run("render");
    succeeds(standalone, /rendered/);
    assert.match(standalone.output, /WARN.*Shiki/i);
    clean(f);
  });
}

test("trap: don't activate a new project if a lazy import fails after npm success. | lazy highlighting prevents activation of an incomplete project", t => {
  const f = lazy(t, "colors/theme.mjs");
  f.hide("node_modules/shiki");
  const args = approval(f.run, /shiki/i);
  stopped(f.run("setup", args), /npm.*(missing|unusable|incomplete)/i);
  assert.ok(!fs.existsSync(f.file(".animatic-packages-1/.complete")));
  assert.equal(f.actions(), "npm ");
});

test("trap: a failed native batch can leave readable files for every line. | conversion outcome retries the entire failed native batch", t => {
  const f = fixture(t);
  story(f, [{ say: "First" }, { say: "Second" }]);
  f.put("tools.mjs", f.read("tools.mjs") + `
    globalThis.setTimeout = cb => setImmediate(cb);
    const start = child.spawn;
    child.spawn = (cmd, args, options) => {
      if (!cmd.startsWith("powershell")) return start(cmd, args, options);
      const list = args.at(-1).match(/ReadAllText\\('([^']+)'/)[1];
      const jobs = JSON.parse(fs.readFileSync(list));
      fs.appendFileSync("batches", String(jobs.length));
      const proc = start(cmd, args, options);
      if (jobs.length > 1) fs.copyFileSync(jobs[0].out, jobs[1].out);
      if (fs.readFileSync("batches", "utf8") === "2") {
        const emit = proc.emit.bind(proc);
        proc.emit = (event, ...values) => event === "close" ? emit(event, 3) : emit(event, ...values);
      }
      return proc;
    };
    syncBuiltinESMExports();
  `);
  succeeds(f.run("speak", ["--engine", "sapi"], { WPS: "20" }), /voiced/);
  assert.equal(f.read("batches"), "22");
  clean(f);
});

for (const subpath of [".", "./runtime"]) {
  test("trap: a surviving require branch cannot satisfy a selected import in a lazy dependency. | lazy highlighting checks the selected export " + subpath, t => {
    const f = fixture(t);
    const root = "node_modules/shiki/";
    f.put(root + "package.json", JSON.stringify({ dependencies: { lazy: "*" } }));
    const dep = root + "node_modules/lazy/";
    f.put(dep + "package.json", JSON.stringify({ exports: {
      [subpath]: { browser: "./browser.js", import: "./required.mjs", require: "./other.cjs", default: "./other.cjs" },
    } }));
    f.put(dep + "other.cjs", "module.exports = true;");
    stopped(f.run("check"), /shiki/i);
    f.put(dep + "required.mjs", "export default true;");
    succeeds(f.run("check"), /Ready/);
    clean(f);
  });
}

test("contract: a mixed storyboard must count only generated audio and generated words. | measured narration ignores mixed recorded lines", t => {
  const f = fixture(t);
  succeeds(f.run("say", [], timed(10, 0)), /sample.wav/);
  const five = [0, 1, 2, 3, 4].map(i => ({ say: "word ".repeat(9) + i }));
  story(f, [...five, { audio: "sample.wav", say: "Recorded", seconds: 14 }]);
  succeeds(f.run("build", noTarget, timed(5, 1215)), /moments/);
  assert.equal(rate(f), 2);
  clean(f);
});

test("contract: render can still produce plain code and report a damaged optional highlighter. | lazy highlighting warns during the standalone render check", t => {
  const f = lazy(t, "colors/theme.mjs");
  const result = f.run("check", ["--stage", "render"]);
  succeeds(result, /Ready for render/);
  assert.match(result.output, /WARN.*Shiki/i);
  succeeds(f.run("check", ["--stage", "speech"]), /Ready for speech/);
  f.hide("node_modules/shiki");
  succeeds(f.run("check", ["--stage", "render"]), /Ready for render/);
  succeeds(f.run("render"), /rendered/);
  clean(f);
});
