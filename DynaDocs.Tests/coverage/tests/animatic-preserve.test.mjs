import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { test } from "node:test";
import { pathToFileURL } from "node:url";
import { approval, fixture, stopped, succeeds } from "./animatic-fixture.mjs";
import { earlier, earlierSample } from "./animatic-record.mjs";

const outputs = ["animatic.mp4", "sheet.png", "build/01.png", "build/frames.json", "build/timeline.json"];
const env = { EXPECT_FRAMES: "30" };
function scene(t) {
  const f = fixture(t);
  for (const name of outputs) f.put(name, "old " + name);
  f.put("art.png", "original");
  f.put("story.json", JSON.stringify([{ image: "art.png", seconds: 1 }]));
  f.put("tools.mjs", f.read("tools.mjs") + `
    const move = fs.renameSync;
    fs.renameSync = (src, dest) => {
      if (process.env.BLOCK_MOVE && dest === path.resolve(process.env.BLOCK_MOVE) && (process.env.ALWAYS_BLOCK || !fs.existsSync("blocked"))) {
        fs.writeFileSync("blocked", "yes");
        throw Error("blocked publication");
      }
      move(src, dest);
    };
    if (process.env.FAIL_VERIFY) child.execFileSync = () => { throw Error("verification failed"); };
    if (process.env.FAIL_SAMPLE) globalThis.setTimeout = cb => setImmediate(cb);
    const start = child.spawn;
    child.spawn = (cmd, args, options) => {
      const proc = start(cmd, args, options);
      if ((process.env.FAIL_SAMPLE && cmd === "espeak") || (process.env.FAIL_COMPARE && args.includes("-nostats"))) {
        const emit = proc.emit.bind(proc);
        proc.emit = (event, ...values) => event === "close" ? emit(event, 1) : emit(event, ...values);
      }
      return proc;
    };
    syncBuiltinESMExports();
  `);
  return earlier(f, ...outputs);
}

function preserved(f, names = outputs) {
  for (const name of names) assert.equal(f.read(name), "old " + name, name);
  assert.equal(f.actions(), "");
  const tree = fs.readdirSync(f.file("."), { recursive: true });
  assert.deepEqual(tree.filter(name => path.basename(name).startsWith(".animatic-")), []);
}

for (const [label, verb, args, entry] of [
  ["recording", "stitch", [], { audio: "animatic.mp4", image: "art.png" }],
  ["default sheet", "build", [], { image: "sheet.png" }],
  ["generated frame", "render", [], { image: "build/01.png" }],
  ["storyboard", "build", ["-o", "story.json"]],
  ["HTML", "render", ["--sheet", "./art.png"], { html: "art.png" }],
  ["stylesheet", "render", ["--css", "style.css", "--sheet", "style.css"]],
  ["source", "render", ["--sheet", "style.css"], { frame: { type: "code", src: "style.css", path: "style.css" } }],
  ["sheet and movie", "build", ["--sheet", "same.mp4", "-o", "nested/../same.mp4"]],
  ["timeline and movie", "stitch", ["-o", "build/timeline.json"]],
  ["cache and sheet", "render", ["--sheet", "build/frames.json"]],
  ["frame and movie", "stitch", ["-o", "build/01.png"]],
]) {
  test("trap: DYD-2608, outputs can also be the only copy of a storyboard input. | preserve inputs before " + label + " collision", t => {
    const f = scene(t);
    const story = JSON.stringify([{ seconds: 1, ...(entry ?? { image: "art.png" }) }]);
    f.put("story.json", story);
    f.put("style.css", "style");
    const result = f.run(verb, args, env);
    preserved(f);
    assert.equal(f.read("story.json"), story);
    assert.equal(f.read("style.css"), "style");
    assert.equal(f.read("art.png"), "original");
    assert.ok(!fs.existsSync(f.file("same.mp4")));
    stopped(result, /collision|conflict/i);
    assert.ok(!fs.existsSync(f.file("page.html")));
  });
}

for (const alias of ["symlink", "hardlink", "parent"]) {
  test("trap: different spellings and inode aliases defeat string comparisons. | preserve inputs through " + alias, t => {
    const f = scene(t);
    if (alias === "parent") fs.symlinkSync(f.file("."), f.file("alias"), "junction");
    else if (alias === "symlink") fs.symlinkSync(f.file("art.png"), f.file("alias"));
    else fs.linkSync(f.file("art.png"), f.file("alias"));
    const result = f.run("build", ["-o", alias === "parent" ? "alias/art.png" : "alias"], env);
    assert.equal(f.read("art.png"), "original");
    assert.equal(f.read(alias === "parent" ? "alias/art.png" : "alias"), "original");
    if (alias === "parent") fs.unlinkSync(f.file("alias"));
    preserved(f);
    stopped(result, alias === "symlink" ? /in the way/ : /collision/);
  });
}

for (const failure of ["timeline", "verify", "compare", "publish", "sheet"]) {
  test("trap: DYD-2608, encoding alone cannot authorize publication. | preserve previous build after " + failure + " failure", t => {
    const f = scene(t);
    const blocked = "build/timeline.json";
    if (failure === "timeline") {
      f.hide(blocked);
      fs.mkdirSync(f.file(blocked));
    }
    const modes = { verify: { FAIL_VERIFY: "1" }, compare: { FAIL_COMPARE: "1" }, publish: { BLOCK_MOVE: blocked }, sheet: { SHEET_FAIL: "capture" } };
    const result = f.run("build", [], { ...env, ...modes[failure] });
    preserved(f, failure === "timeline" ? outputs.slice(0, -1) : outputs);
    if (failure === "timeline") assert.ok(fs.statSync(f.file(blocked)).isDirectory());
    stopped(result, /timeline|verification failed|ffmpeg|blocked publication|sheet failed/i);
    if (failure === "publish") assert.ok(fs.existsSync(f.file("blocked")));
  });
}

test("contract: a warning still delivers the movie, and a cached render still resolves the final frame. | preserve warnings and reusable published paths", t => {
  const f = scene(t);
  succeeds(f.run("build", [], { EXPECT_FRAMES: "60" }), /WARN the video has 60 frames/);
  assert.equal(f.read("animatic.mp4"), "video");
  assert.equal(f.read("sheet.png"), "frame");
  assert.equal(JSON.parse(f.read("build/timeline.json"))[0].frame, f.file("build/01.png"));
  succeeds(f.run("build", [], env), /rendered 0 frames .*1 unchanged/);
  preserved(f, []);
});

test("trap: a failed speech conversion used to unlink the caller's sample. | preserve sample on failed synthesis and replace on success", t => {
  const f = scene(t);
  const prior = earlierSample(f);
  const flags = ["--engine", "espeak"];
  const result = f.run("say", flags, { FAIL_SAMPLE: "1" });
  preserved(f, []);
  assert.deepEqual(fs.readFileSync(f.file("sample.wav")), prior);
  stopped(result, /failed|ffmpeg|exit/i);
  succeeds(f.run("say", flags), /sample.wav/);
  assert.match(f.read("sample.wav"), /^RIFF/);
  assert.notDeepEqual(fs.readFileSync(f.file("sample.wav")), prior);
});

for (const target of ["art.png", "sheet.png", "new.png"]) {
  test("trap: screenshot errors may follow a partial file write, and a page may use the file at the output path. | preserve files around a screenshot to " + target, t => {
    const f = scene(t);
    const module = "node_modules/playwright/index.js";
    f.put(module, f.read(module).replace('fs.writeFileSync(path, "frame");', 'fs.writeFileSync(path, "partial"); throw Error("capture failed");'));
    const url = pathToFileURL(f.file("art.png")).href;
    const result = f.run("screenshot", [url, "-o", target]);
    assert.equal(f.read("art.png"), "original");
    preserved(f);
    stopped(result, target === "new.png" ? /capture failed/ : /exists\. Move it, or choose another -o path/);
    assert.ok(!fs.existsSync(f.file("new.png")));
  });
}

for (const [name, entry] of [["shiki", "dist/index.mjs"], ["playwright", "index.js"], ["kokoro-js", "dist/kokoro.cjs"]]) {
  for (const phase of ["setup", "reuse"]) {
    test("trap: DYD-2608, actual nested imports can succeed by borrowing a legacy dependency. | local closure for " + name + " during " + phase, t => {
      const f = fixture(t);
      const root = "node_modules/" + name;
      const bridge = root + "/node_modules/bridge";
      const leaf = "node_modules/@shikijs/core";
      const local = bridge + "/" + leaf;
      const numbered = ".animatic-packages-1/";
      const source = root + "/" + entry;
      const prefix = name === "shiki" ? 'import "bridge";' : 'require("bridge");';
      f.put(source, prefix + f.read(source));
      f.put(bridge + "/index.js", 'module.exports = require("@shikijs/core");');
      f.put(leaf + "/index.js", 'require("node:fs").writeFileSync("borrowed", "yes");');
      if (phase === "reuse") f.put(local + "/index.js", "module.exports = 1;");
      f.hide(root);
      const match = new RegExp(name, "i");
      const approved = approval(f.run, match);
      const result = f.run("setup", approved);
      if (phase === "setup") {
        stopped(result, /npm.*(missing|unusable|incomplete)/i);
        assert.ok(!fs.existsSync(f.file(numbered + ".complete")));
      } else {
        succeeds(result, /step complete/);
        succeeds(f.run("check"), /Ready/);
        f.hide(numbered + local);
        stopped(f.run("check"), match);
      }
      assert.ok(!fs.existsSync(f.file("borrowed")), "ancestor module ran");
      assert.equal(f.actions(), "npm ");
    });
  }
}

test("trap: a required lazy import need not run during the initial import. | local closure checks required lazy imports without scanning unrelated projects", t => {
  const f = fixture(t);
  const root = "node_modules/shiki";
  f.put(root + "/package.json", JSON.stringify({ dependencies: { bridge: "*" }, optionalDependencies: { skipped: "*" } }));
  f.put(root + "/node_modules/bridge/index.js", "module.exports = () => require('leaf');");
  f.put(root + "/node_modules/bridge/package.json", JSON.stringify({ dependencies: { leaf: "*" } }));
  f.put(root + "/node_modules/leaf/package.json", '{"name":"leaf"}');
  f.put(root + "/node_modules/leaf/index.js", "module.exports = 1;");
  f.put("node_modules/leaf/index.js", "module.exports = 2;");
  f.put("node_modules/unrelated/package.json", '{"dependencies":{"other":"*"}}');
  f.hide(root);
  succeeds(f.run("setup", approval(f.run, /shiki/)), /step complete/);
  succeeds(f.run("check"), /Ready/);
  f.hide(".animatic-packages-1/" + root + "/node_modules/leaf");
  stopped(f.run("check"), /shiki/i);
  succeeds(f.run("check", ["--stage", "speech"]), /Ready/);
  assert.equal(f.actions(), "npm ");
});

test("trap: a destination that stays unwritable must never need a second rename to restore it. | preserve previous movie when every rename to it fails", t => {
  const f = scene(t);
  const result = f.run("build", [], { ...env, BLOCK_MOVE: "animatic.mp4", ALWAYS_BLOCK: "1" });
  preserved(f);
  stopped(result, /blocked publication/);
});

test("trap: another moment may use the generated take as an external recording. | preserve generated voice used as input or movie", t => {
  const f = scene(t);
  const line = { say: "Hello", image: "art.png" };
  const story = entries => f.put("story.json", JSON.stringify(entries));
  story([line]);
  succeeds(f.run("speak", [], { SYNTH_OK: "1", WPS: "20" }), /voiced/);
  const [name] = fs.readdirSync(f.file("build/voice"));
  const file = "build/voice/" + name;
  const before = fs.readFileSync(f.file(file));
  stopped(f.run("build", ["-o", file]), /collision/i);
  story([line, { image: "art.png", audio: file }]);
  stopped(f.run("speak"), /collision/i);
  assert.deepEqual(fs.readFileSync(f.file(file)), before);
  preserved(f);
});

test("trap: DYD-3715, a failed build leaves no first frame or movie behind, but keeps the narration it finished. | preserve empty destinations and finished narration on late failure", t => {
  const f = scene(t);
  for (const name of outputs) f.hide(name);
  f.put("story.json", JSON.stringify([{ image: "art.png", say: "Hello" }]));
  stopped(f.run("build", [], { SYNTH_OK: "1", WPS: "20", BLOCK_MOVE: "build/timeline.json" }), /blocked publication/);
  for (const name of outputs) assert.ok(!fs.existsSync(f.file(name)), name);
  assert.equal(fs.readdirSync(f.file("build/voice")).length, 1);
  preserved(f, []);
});

for (const engine of ["sapi", "say"]) {
  test("trap: the native tools need path translation on WSL and an AIFF decoder for macOS say. | native readiness for " + engine, t => {
    const f = scene(t);
    f.put("tools.mjs", f.read("tools.mjs") + `
      const invoke = child.spawnSync;
      child.spawnSync = (command, args, options) => {
        if (command === "say") return { status: 0, stdout: "Samantha en_US" };
        if (command === "wslpath") {
          if (args[0] !== "-w" || !path.isAbsolute(args[1])) throw Error("wrong wslpath args");
          return { status: process.env.BROKEN_NATIVE ? 1 : 0, stdout: "translated" };
        }
        if (command === "ffmpeg" && args.includes("pcm_s16le")) {
          const input = args[args.indexOf("-i") + 1];
          if (input.endsWith(".aiff")) {
            const aiff = fs.readFileSync(input);
            if (aiff.toString("ascii", 0, 4) !== "FORM" || aiff.toString("ascii", 8, 16) !== "AIFFCOMM" ||
                aiff.toString("ascii", 38, 42) !== "SSND" || aiff.readUInt32BE(4) !== aiff.length - 8 ||
                aiff.readUInt32BE(22) * 2 !== aiff.length - 54) throw Error("invalid AIFF");
            if (process.env.BROKEN_NATIVE) return { status: 1 };
            const wav = Buffer.alloc(44 + 9600, 0);
            wav.write("RIFF"); wav.writeUInt32LE(wav.length - 8, 4);
            wav.write("WAVEfmt ", 8); wav.writeUInt32LE(16, 16);
            wav.writeUInt16LE(1, 20); wav.writeUInt16LE(1, 22); wav.writeUInt32LE(48000, 24);
            wav.writeUInt16LE(16, 34); wav.write("data", 36); wav.writeUInt32LE(9600, 40);
            fs.writeFileSync(args.at(-1), wav);
            return { status: 0 };
          }
        }
        return invoke(command, args, options);
      };
      syncBuiltinESMExports();
    `);
    const args = ["--engine", engine];
    const native = { WSL_DISTRO_NAME: "fixture" };
    const broken = { ...native, BROKEN_NATIVE: "1" };
    for (const flags of [args, [...args, "--stage", "speech"]]) {
      succeeds(f.run("check", flags, native), /Ready/);
      stopped(f.run("check", flags, broken), engine === "say" ? /AIFF/i : /wslpath/i);
    }
    succeeds(f.run("check", [...args, "--stage", "render"], broken), /Ready/);
    assert.equal(f.actions(), "");
  });
}

test("trap: a previously cached frame may have become the next storyboard's source. | preserve retired cached frame serving as a source", t => {
  const f = scene(t);
  const old = "build/02.png";
  f.put(old, "caller");
  f.put("build/frames.json", JSON.stringify({ [f.file(old)]: { key: "old" } }));
  earlier(f, "build/frames.json");
  f.put("story.json", JSON.stringify([{ image: old, seconds: 1 }]));
  const result = f.run("build", [], env);
  assert.equal(f.read(old), "caller");
  succeeds(result, /no warnings/);
});

test("trap: output rollback includes a proposed timing calibration. | preserve calibrated rate after a late publication failure", t => {
  const f = scene(t);
  f.put("story.json", JSON.stringify([{ say: "Hello", image: "art.png", seconds: 22 }]));
  stopped(f.run("build", ["--target", "0"], { SYNTH_OK: "1", WPS: String(20 / 22), BLOCK_MOVE: "build/timeline.json" }), /blocked publication/);
  assert.deepEqual(f.rates(), {});
  preserved(f);
});
