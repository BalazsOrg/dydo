import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { test } from "node:test";
import { approval, fixture, stopped, succeeds } from "./animatic-fixture.mjs";
import { earlier } from "./animatic-record.mjs";

const project = n => ".animatic-packages-" + n;

// Extend the existing offline doubles. No command in this fixture reaches a real installer or encoder.
function setup(t) {
  const f = fixture(t);
  f.put("tools.mjs", f.read("tools.mjs") + `
    const convert = child.spawn;
    child.spawn = (cmd, args, options) => {
      if (cmd !== "ffmpeg" || !args.includes("pcm_s16le")) return convert(cmd, args, options);
      const input = args[args.indexOf("-i") + 1];
      const data = fs.readFileSync(input);
      if (data.toString("ascii", 0, 4) !== "RIFF") return convert(cmd, args, options);
      if (data.length !== 44 + 4410 * 4 || data.readUInt16LE(22) !== 2 || data.readUInt32LE(24) !== 44100 ||
          data.readInt16LE(44) !== 7000 || data.readInt16LE(46) !== -1000) throw Error("wrong recording");
      fs.writeFileSync("converted", input);
      const proc = convert(cmd, args, options);
      if (child.spawnSync(cmd, args, options).status) throw Error("recording conversion failed");
      // Derive the 48 kHz mono samples from both source channels.
      const converted = fs.readFileSync(args.at(-1));
      for (let i = 0; i < 4800; i++) {
        const offset = 44 + 4 * Math.floor(i * 44100 / 48000);
        converted.writeInt16LE((data.readInt16LE(offset) + data.readInt16LE(offset + 2)) / 2, 44 + 2 * i);
      }
      fs.writeFileSync(args.at(-1), converted);
      return proc;
    };
    const simulate = child.spawnSync;
    child.spawnSync = (command, args, options) => {
      if (command === "npm") {
        const mode = process.env.NPM_MODE;
        const skip = ["dry-run", "package-lock-only"].some(key => {
          const inherited = Object.entries(options.env).some(([k,v]) =>
            k.toLowerCase().replaceAll("_", "-") === "npm-config-" + key && v === "true");
          return !args.includes("--" + key + "=false") && (inherited || mode === key);
        });
        if (skip || mode === "empty") {
          fs.appendFileSync("actions", "npm ");
          return {status:0};
        }
        const result = simulate(command, args, options);
        const modules = path.join(options.cwd, "node_modules");
        if (mode === "partial") fs.renameSync(path.join(modules, "shiki"), path.join(modules, "missing"));
        if (mode === "broken") fs.writeFileSync(path.join(modules, "shiki/dist/index.mjs"), "export const inactive = true;");
        if (mode === "core") fs.renameSync(path.join(modules, "playwright-core"), path.join(modules, "missing"));
        if (mode === "transformers") fs.renameSync(path.join(modules, "@huggingface"), path.join(modules, "missing"));
        if (mode === "voice") fs.renameSync(path.join(modules, "kokoro-js/voices"), path.join(modules, "missing"));
        return result;
      }
      if (command === "ffmpeg" && args.includes("libx264")) {
        const [list, track] = args.flatMap((arg, i) => arg === "-i" ? [args[i + 1]] : []);
        if (path.basename(path.dirname(list)) !== "probe") {
          const entries = fs.readFileSync(list, "utf8").split("\\n").filter(l => l.startsWith("file "));
          const files = entries.map(l => path.resolve(path.dirname(list), l.slice(6, -1)));
          if (files.length < 2 || files.some(file => !fs.existsSync(file))) return {status:1, stderr:"missing PNG"};
          const pcm = fs.readFileSync(track);
          if (fs.existsSync("converted") && (pcm.readInt16LE(44) !== 3000 ||
              pcm.readInt16LE(44 + 2 * 2400) !== 5000 || pcm.readInt16LE(44 + 2 * 4800) !== 0)) {
            throw Error("wrong downmix or resampled duration");
          }
          fs.writeFileSync("encode-inputs", JSON.stringify({list, track, files}));
          if (process.env.FAIL_ENCODE) {
            fs.writeFileSync(args.at(-1), "partial");
            return {status:1, stderr:"synthetic encode failure"};
          }
        }
      }
      return simulate(command, args, options);
    };
    syncBuiltinESMExports();
  `);
  return f;
}

function recording() {
  const data = Buffer.alloc(44 + 4410 * 4, 17);
  data.write("RIFF");
  data.writeUInt32LE(data.length - 8, 4);
  data.write("WAVEfmt ", 8);
  data.writeUInt32LE(16, 16);
  data.writeUInt16LE(1, 20);
  data.writeUInt16LE(2, 22);
  data.writeUInt32LE(44100, 24);
  data.writeUInt32LE(44100 * 4, 28);
  data.writeUInt16LE(4, 32);
  data.writeUInt16LE(16, 34);
  data.write("data", 36);
  data.writeUInt32LE(data.length - 44, 40);
  for (let i = 0; i < 4410; i++) {
    data.writeInt16LE(i < 2205 ? 7000 : 11000, 44 + 4 * i);
    data.writeInt16LE(-1000, 46 + 4 * i);
  }
  return data;
}

const sapi = ["--engine", "sapi"];
function recordedStory(f, audio) {
  f.put("story.json", JSON.stringify([{ audio, seconds: 1, frame: { type: "title", headline: "Recorded" } }]));
  f.put(audio, recording());
  f.put("build/01.png", "frame");
  earlier(f, "build/01.png");
}

// Job: trap: DYD-2603, an actual input take and a caller's concat list were overwritten even on failure.
for (const verb of ["stitch", "build"]) {
  for (const fail of [false, true]) {
    test("recording collision during " + verb + (fail ? " failure" : " success"), t => {
      const f = setup(t);
      const audio = verb === "build" ? "build/track.wav" : "takes/line.wav";
      recordedStory(f, audio);
      if (verb === "stitch") f.put("build/track.wav", "existing track");
      f.put("build/frames.ffconcat", "existing list");
      f.put("result.mp4", "previous movie");
      earlier(f, "result.mp4");
      const scratch = f.file("private temp");
      fs.mkdirSync(scratch);
      const env = { TMPDIR: scratch, TMP: scratch, TEMP: scratch, EXPECT_FRAMES: "30" };
      if (fail) env.FAIL_ENCODE = "1";
      const result = f.run(verb, [...sapi, "--target", "0", "-o", "result.mp4"], env);
      if (fail) stopped(result, /synthetic encode failure/);
      else succeeds(result, verb === "build" ? /no warnings/ : /moments/);
      assert.ok(fs.readFileSync(f.file(audio)).equals(recording()), "input recording changed");
      if (verb === "stitch") assert.ok(f.read("build/track.wav") === "existing track", "track sentinel changed");
      assert.equal(f.read("build/frames.ffconcat"), "existing list");
      assert.equal(f.read("result.mp4"), fail ? "previous movie" : "video");
      const { list, track, files } = JSON.parse(f.read("encode-inputs"));
      assert.equal(f.read("converted"), f.file(audio));
      assert.equal(files[0], files[1]);
      assert.equal(path.basename(files[0]), "01.png");
      if (verb === "stitch") assert.equal(files[0], f.file("build/01.png"));
      else assert.equal(fs.existsSync(files[0]), false);
      for (const input of [list, track]) assert.ok(!fs.existsSync(path.dirname(input)));
      assert.deepEqual(fs.readdirSync(scratch), []);
      assert.deepEqual(fs.readdirSync(f.file("build/voice")), []);
      assert.equal(fs.existsSync(f.file("build/timeline.json")), !fail);
      assert.equal(f.actions(), "");
    });
  }
}

// Job: trap: DYD-2603, npm can report success without placing any files in the selected project.
for (const mode of ["dry-run", "package-lock-only"]) {
  test("npm completion overrides inherited " + mode, t => {
    const f = setup(t);
    f.hide("node_modules/shiki");
    const approved = approval(f.run, /shiki/);
    const env = { NPM_MODE: mode, ["NPM_CONFIG_" + mode.toUpperCase().replaceAll("-", "_")]: "true" };
    succeeds(f.run("setup", approved, env), /step complete/);
    succeeds(f.run("check"), /Ready/);
    assert.equal(f.read(project(1) + "/.complete"), "shiki");
    assert.equal(f.actions(), "npm ");
  });
}

// Job: trap: DYD-2603, an incomplete project must not shadow a working older package or borrow a parent.
for (const mode of ["empty", "partial", "broken", "core", "transformers", "voice"]) {
  test("npm completion refuses " + mode + " despite exit zero", t => {
    const f = setup(t);
    const name = { core: "playwright", voice: "kokoro-js", transformers: "kokoro-js" }[mode] ?? "shiki";
    // A selected but damaged numbered project has a usable ancestor in the legacy home.
    f.put(project(1) + "/.complete", name);
    if (mode === "partial") f.hide("node_modules/playwright");
    const before = f.read("node_modules/" + name + (name === "kokoro-js" ? "/package.json" : "/index.js"));
    const approved = approval(f.run, new RegExp(name, "i"));
    const result = f.run("setup", approved, { NPM_MODE: mode });
    stopped(result, /npm.*(missing|unusable|incomplete)/i);
    assert.doesNotMatch(result.output, /step complete/);
    assert.ok(!fs.existsSync(f.file(project(2) + "/.complete")));
    assert.equal(f.read("node_modules/" + name + (name === "kokoro-js" ? "/package.json" : "/index.js")), before);
    stopped(f.run("setup", approved), /approval/);
    assert.equal(f.actions(), "npm ");
    succeeds(f.run("setup", approval(f.run, new RegExp(name, "i"))), /step complete/);
    succeeds(f.run("check"), /Ready/);
    assert.equal(f.actions(), "npm npm ");
  });
}

// Job: trap: DYD-2603, full SAPI builds may include recordings requiring PCM conversion.
for (const missing of ["encoder", "muxer", "stereo"]) {
  test("recorded SAPI audio requires " + missing + " only in the full pipeline", t => {
    const f = setup(t);
    recordedStory(f, "takes/line.wav");
    const env = { NO_PCM: missing };
    for (const verb of ["check", "build"]) stopped(f.run(verb, sapi, env), /ffmpeg.*WAV/i);
    succeeds(f.run("check", [...sapi, "--stage", "speech"], env), /Ready for speech/);
    succeeds(f.run("check", [...sapi, "--stage", "render"], env), /Ready for render/);
    succeeds(f.run("render", sapi, env), /rendered/);
    succeeds(f.run("say", [...sapi, "--voice", "native"], { ...env, MISSING_BIN: "ffmpeg" }), /sample.wav/);
    assert.ok(fs.readFileSync(f.file("takes/line.wav")).equals(recording()), "input recording changed");
    assert.equal(f.actions(), "");
  });
}

// Job: contract: DYD-2603, screenshot recipes use the renderer's offline package discovery.
for (const home of ["legacy", "numbered", "missing"]) {
  test("offline screenshot uses " + home + " Playwright", t => {
    const f = setup(t);
    if (home !== "legacy") f.hide("node_modules/playwright");
    if (home === "numbered") {
      const render = (verb, flags) => f.run(verb, ["--stage", "render", ...flags]);
      succeeds(render("setup", approval(render, /playwright/)), /step complete/);
      f.put(project(2) + "/node_modules/playwright/index.js", "throw Error('incomplete')");
    }
    const result = f.run("screenshot", ["http://localhost:3000/orders", "-o", "page.png"], {
      TRACE_BROWSER: "1", MISSING_BIN: "ffmpeg",
    });
    if (home === "missing") stopped(result, /check --stage render/);
    else {
      succeeds(result, /page.png/);
      assert.equal(f.read("page.png"), "frame");
      assert.equal(f.read("browser-source"), f.file((home === "numbered" ? project(1) + "/" : "") + "node_modules/playwright"));
    }
    assert.equal(f.actions(), home === "numbered" ? "npm " : "");
  });
}

// Job: trap: a supported source recording may already occupy the default MP4 path.
for (const verb of ["stitch", "build"]) {
  test("recording collision at the default movie path for " + verb, t => {
    const f = setup(t);
    recordedStory(f, "animatic.mp4");
    const result = f.run(verb, [...sapi, "--target", "0"], { EXPECT_FRAMES: "30" });
    assert.ok(fs.readFileSync(f.file("animatic.mp4")).equals(recording()), "lost input recording");
    stopped(result, /collision/i);
    assert.ok(!fs.existsSync(f.file("converted")));
    assert.equal(f.read("build/01.png"), "frame");
    assert.equal(f.actions(), "");
  });
}
