import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { test } from "node:test";
import { pathToFileURL } from "node:url";
import { fixture, approval, succeeds, stopped } from "./animatic-fixture.mjs";
import { earlier, earlierSample } from "./animatic-record.mjs";

function isolated(t, extra = "") {
  const f = fixture(t);
  f.put("tools.mjs", f.read("tools.mjs") + "\n" + extra + "\nsyncBuiltinESMExports();");
  f.put("art.png", "art");
  f.put("story.json", JSON.stringify([{ image: "art.png", seconds: 1 }]));
  return f;
}

function clean(f) {
  const tree = fs.readdirSync(f.file("."), { recursive: true });
  assert.deepEqual(tree.filter(name => path.basename(name).startsWith(".animatic-")), []);
  assert.equal(f.actions(), "");
}

function browser(t) {
  const f = isolated(t);
  f.put("frame.html", '<link rel="stylesheet" href="style.css"><img src="sheet.png">');
  f.put("story.json", JSON.stringify([{ html: "frame.html", seconds: 1 }]));
  f.put("style.css", 'body{background:url("art.png")}');
  f.put("sheet.png", "source");
  const pw = "node_modules/playwright/index.js";
  f.put(pw, f.read(pw).replace("on() {}", 'on(event, fn) { this[event] = fn; }')
    .replace('fail("navigate");', `
      fail("navigate");
      if (!sheet) {
        const { pathToFileURL } = require("node:url");
        for (const asset of ["frame.html", "style.css", "sheet.png", "art.png"]) {
          const url = pathToFileURL(path.resolve(asset)).href + "?version=1#icon";
          this.request?.({ url: () => url });
        }
        this.request?.({ url: () => "data:text/plain,test" });
      }
    `));
  return f;
}

for (const verb of ["build", "render", "screenshot"]) {
  test("contract: DYD-3992, a file no build made is refused as an output, here one a page loads. | a file a page uses is not replaced by " + verb, t => {
    const f = browser(t);
    const url = pathToFileURL(f.file("frame.html")).href;
    const good = { build: ["--sheet", "safe.png"], render: ["--sheet", "safe.png"], screenshot: [url, "-o", "safe.png"] };
    const bad = { build: [], render: ["--sheet", "style.css"], screenshot: [url, "-o", "alias.png"] };
    fs.linkSync(f.file("art.png"), f.file("alias.png"));
    const env = { EXPECT_FRAMES: "30" };
    succeeds(f.run(verb, good[verb], env), /no warnings|rendered|screenshot/);
    const previous = f.read("style.css");
    const result = f.run(verb, bad[verb], env);
    assert.equal(f.read("sheet.png"), "source");
    assert.equal(f.read("style.css"), previous);
    assert.equal(f.read("alias.png"), "art");
    assert.equal(f.read("safe.png"), "frame");
    stopped(result, /in the way|exists/);
    clean(f);
  });
}

function failedWrite(t) {
  return isolated(t, `
    const write = fs.writeFileSync;
    fs.writeFileSync = (file, data, ...rest) => {
      if (typeof file === "string" && process.env.FAIL_WRITE) {
        if (file.endsWith(".mp4") && data === "video" && path.basename(path.dirname(file)) !== "probe") {
          write("encoded", file);
        }
        if (path.basename(file) === process.env.FAIL_WRITE) {
          write(file, String(data).slice(0, 3));
          write("partial", file);
          throw Object.assign(Error("ENOSPC during " + file), { code: "ENOSPC" });
        }
      }
      return write(file, data, ...rest);
    };
  `);
}

for (const verb of ["build", "stitch"]) {
  for (const failure of ["timeline.json"]) {
    test("trap: DYD-2612, an actual partial output write was outside rollback. | late write failure in " + verb + " at " + failure, t => {
      const f = failedWrite(t);
      const old = ["animatic.mp4", "sheet.png", "build/01.png", "build/timeline.json"];
      for (const name of old) f.put(name, "old " + name);
      earlier(f, ...old);
      f.put("story.json", JSON.stringify([{ image: "art.png", say: "A line", seconds: 22 }]));
      const env = { SYNTH_OK: "1", WPS: String(20 / 22), EXPECT_FRAMES: "660" };
      const args = ["--target", "0"];
      if (verb === "stitch") succeeds(f.run("speak", args, env), /voiced/);
      const result = f.run(verb, args, { ...env, FAIL_WRITE: failure });
      stopped(result, /ENOSPC/);
      assert.equal(path.basename(f.read("partial")), failure);
      assert.ok(!fs.existsSync(f.read("encoded")));
      assert.deepEqual(f.rates(), {});
      for (const name of old) assert.equal(f.read(name), "old " + name);
      assert.ok(!fs.existsSync(f.read("partial")));
      clean(f);
      succeeds(f.run(verb, args, env), /moments/);
      assert.equal(f.rates()["kokoro:af_heart"], 0.091);
      assert.equal(f.read("animatic.mp4"), "video");
      clean(f);
    });
  }
}

function custom(t) {
  return isolated(t, `
    globalThis.setTimeout = cb => setImmediate(cb);
    const start = child.spawn;
    child.spawn = (cmd, args, options) => {
      if (!cmd.startsWith("synthesize ")) return start(cmd, args, options);
      const attempt = fs.existsSync("tries") ? fs.readFileSync("tries", "utf8").length + 1 : 1;
      fs.appendFileSync("tries", "x");
      const file = cmd.split(/["']/)[1] + ".wav";
      if (fs.existsSync(file)) throw Error("reused a stale file");
      const proc = start(cmd, args, options);
      const success = process.env.RETRY === "success" && attempt === 2;
      if (attempt > 1 && process.env.RETRY === "empty") fs.renameSync(file, "discarded-" + attempt);
      const emit = proc.emit.bind(proc);
      proc.emit = (event, ...values) => event === "close"
        ? emit(event, success || (attempt > 1 && process.env.RETRY === "empty") ? 0 : 7)
        : emit(event, ...values);
      return proc;
    };
  `);
}

for (const mode of ["failure", "empty", "success"]) {
  test("trap: DYD-2612, failed commands can leave a decodable but incomplete recording. | command status and retry " + mode, t => {
    const f = custom(t);
    const prior = earlierSample(f);
    const result = f.run("say", ["--tts-command", "synthesize {out}"], { RETRY: mode });
    if (mode === "success") {
      succeeds(result, /sample.wav/);
      assert.match(f.read("sample.wav"), /^RIFF/);
      assert.notDeepEqual(fs.readFileSync(f.file("sample.wav")), prior);
      assert.equal(f.read("tries"), "xx");
    } else {
      assert.deepEqual(fs.readFileSync(f.file("sample.wav")), prior);
      stopped(result, /say/i);
      assert.doesNotMatch(result.output, /is not defined|ReferenceError/i);
      assert.equal(f.read("tries"), "xxxx");
    }
    clean(f);
  });
}

const numbered = ".animatic-packages-1/";
function nested(t, esm) {
  const f = isolated(t, 'import Module from "node:module"; if (process.env.NO_SYNC) Module.registerHooks = undefined;');
  f.put("node_modules/shiki/dist/index.mjs", 'import "bridge";' + f.read("node_modules/shiki/dist/index.mjs"));
  const bridge = "node_modules/shiki/node_modules/bridge/";
  if (esm) {
    f.put(bridge + "package.json", '{"main":"index.mjs"}');
    f.put(bridge + "index.mjs", 'import "@shikijs/core";');
  } else f.put(bridge + "index.js", 'require("@shikijs/core");');
  f.put("node_modules/@shikijs/core/index.js", 'require("node:fs").writeFileSync("borrowed","yes")');
  return f;
}

for (const esm of [false, true]) {
  test("trap: DYD-2612, the supported path without synchronous import hooks must check both module systems. | module boundary without sync hooks on " + (esm ? "ESM" : "CJS"), t => {
    const f = nested(t, esm);
    const env = { NO_SYNC: "1" };
    f.hide("node_modules/shiki");
    const args = approval(f.run, /shiki/, env);
    const result = f.run("setup", args, env);
    assert.ok(!fs.existsSync(f.file("borrowed")), result.output);
    stopped(result, /npm.*(missing|unusable|incomplete)/i);
    assert.ok(!fs.existsSync(f.file(numbered + ".complete")));
    f.put("node_modules/shiki.absent/node_modules/@shikijs/core/index.js", "module.exports = {};");
    succeeds(f.run("setup", approval(f.run, /shiki/, env), env), /step complete/);
    succeeds(f.run("check", [], env), /Ready/);
    f.hide(".animatic-packages-2/node_modules/shiki/node_modules/@shikijs/core");
    stopped(f.run("check", [], env), /shiki/i);
    assert.ok(!fs.existsSync(f.file("borrowed")));
    assert.equal(f.actions(), "npm npm ");
  });
}

for (const missing of ["index", "main", "exports"]) {
  test("trap: an installed directory alone does not provide the lazy entry. | module boundary checks missing lazy " + missing, t => {
    const f = isolated(t);
    const root = "node_modules/shiki/";
    f.put(root + "package.json", '{"dependencies":{"lazy":"*"}}');
    const dep = root + "node_modules/lazy/";
    const manifests = { index: {}, main: { main: "entry.js" }, exports: { exports: { ".": { import: "./entry.js" } } } };
    f.put(dep + "package.json", JSON.stringify(manifests[missing]));
    f.put("node_modules/lazy/index.js", "module.exports = 2;");
    stopped(f.run("check"), /shiki/i);
    f.put(dep + (missing === "index" ? "index.js" : "entry.js"), "module.exports = 1;");
    succeeds(f.run("check"), /Ready/);
    assert.equal(f.actions(), "");
  });
}

for (const noSync of ["", "1"]) {
  test("trap: optional Shiki lives in a separate project from Playwright. | module boundary during standalone render " + (noSync ? "legacy hooks" : "sync hooks"), t => {
    const f = nested(t, false);
    f.put("sample.js", "<tag> & value");
    f.put("story.json", '[{"seconds":2,"frame":{"type":"code","path":"sample.js","src":"sample.js"}}]');
    f.put(numbered + "node_modules/placeholder", "");
    fs.renameSync(f.file("node_modules/shiki"), f.file(numbered + "node_modules/shiki"));
    f.put(numbered + ".complete", "shiki");
    const result = f.run("render", [], { NO_SYNC: noSync });
    assert.ok(!fs.existsSync(f.file("borrowed")), result.output);
    succeeds(result, /rendered/);
    assert.match(f.read("page.html"), /&lt;tag&gt; &amp; value/);
    assert.equal(f.actions(), "");
  });
}

for (const verb of ["say", "speak", "build"]) {
  test("trap: checking the OS temp directory alone misses an untranslatable output mount. | native job parent for " + verb, t => {
    const f = isolated(t, `
      const invoke = child.spawnSync;
      child.spawnSync = (command, args, options) => {
        if (command !== "wslpath") return invoke(command, args, options);
        const dir = args[1];
        const blocked = dir.startsWith(process.cwd() + path.sep);
        if (blocked) fs.writeFileSync("job-check", dir);
        return { status: blocked ? 1 : 0, stdout: "translated" };
      };
    `);
    f.put("story.json", JSON.stringify([{ image: "art.png", say: "A line" }]));
    succeeds(f.run("say", ["--engine", "espeak", "-o", "samples/test.wav"]), /test\.wav/);
    const prior = fs.readFileSync(f.file("samples/test.wav"));
    const result = f.run(verb, ["--engine", "sapi", "--target", "0", ...(verb === "say" ? ["-o", "samples/test.wav"] : [])],
      { WSL_DISTRO_NAME: "fixture" });
    stopped(result, /wslpath/i);
    assert.ok(f.read("job-check").startsWith(f.file(verb === "say" ? "samples" : "build/voice")));
    assert.deepEqual(fs.readFileSync(f.file("samples/test.wav")), prior);
    clean(f);
  });
}

test("trap: Node before 18.19 needs a startup loader, with the original command dispatched once. | module boundary via the startup loader", t => {
  const f = nested(t, true);
  const injected = f.read("tools.mjs").replace("child.spawnSync = (command", "const launchNode = child.spawnSync; child.spawnSync = (command");
  f.put("tools.mjs", injected + `
    Module.registerHooks = Module.register = undefined;
    const fake = child.spawnSync;
    child.spawnSync = (cmd, args, options) => {
      if (cmd !== process.execPath || !args.includes("--experimental-loader")) return fake(cmd, args, options);
      const [preload, tools, flag, loader, script, verb] = args;
      if (preload !== "--import" || tools !== "./tools.mjs" || flag !== "--experimental-loader" ||
          !loader.endsWith("/import-boundary.mjs") || script !== process.argv[1] || verb !== "check" ||
          options.env.ANIMATIC_HOME !== process.cwd() || fs.existsSync("launched")) throw Error("wrong loader launch");
      fs.writeFileSync("launched", "once");
      return launchNode(cmd, args, options);
    };
    syncBuiltinESMExports();
  `);
  f.put(numbered + "node_modules/placeholder", "");
  fs.renameSync(f.file("node_modules/shiki"), f.file(numbered + "node_modules/shiki"));
  f.put(numbered + ".complete", "shiki");
  const result = f.run("check");
  assert.ok(!fs.existsSync(f.file("borrowed")), result.output);
  stopped(result, /shiki/i);
  assert.equal(f.read("launched"), "once");
  assert.equal(f.actions(), "");
});

test("trap: a broken optional package should retain the escaped plain-code path. | module boundary before using optional Shiki with a missing lazy entry", t => {
  const f = isolated(t);
  const root = numbered + "node_modules/shiki/";
  f.put(numbered + ".complete", "shiki");
  f.put(root + "package.json", '{"dependencies":{"lazy":"*"}}');
  f.put(root + "node_modules/lazy/package.json", '{"main":"gone.js"}');
  f.put(root + "dist/index.mjs", 'import fs from "node:fs"; fs.writeFileSync("entered","yes");');
  f.put("sample.js", "<tag> & value");
  f.put("story.json", '[{"seconds":2,"frame":{"type":"code","path":"sample.js","src":"sample.js"}}]');
  const result = f.run("render");
  assert.ok(!fs.existsSync(f.file("entered")), result.output);
  succeeds(result, /rendered/);
  assert.match(f.read("page.html"), /&lt;tag&gt; &amp; value/);
  assert.equal(f.actions(), "");
});

test("contract: DYD-3992, a file no build made is refused as an output, here one a cached stylesheet loads. | a file a cached stylesheet uses is not replaced", t => {
  const f = isolated(t);
  f.put("style.css", "body {background-image:url(" + pathToFileURL(f.file("asset.png")).href + ")}");
  f.put("asset.png", "source");
  const pw = "node_modules/playwright/index.js";
  f.put(pw, f.read(pw).replace("on() {}", 'on(event, fn) { this[event] = fn; }')
    .replace("async setContent(html) {", 'async setContent(html) { this.request?.({url: () => require("node:url").pathToFileURL(path.resolve("asset.png")).href});'));
  const flags = ["--css", "style.css"];
  succeeds(f.run("render", flags), /rendered/);
  const result = f.run("render", [...flags, "--sheet", "asset.png"]);
  assert.equal(f.read("asset.png"), "source");
  stopped(result, /in the way/);
  clean(f);
});

test("trap: an earlier output can be swapped for another file while the frames are drawn. | a file swapped in during a render is not replaced", t => {
  const f = browser(t);
  const pw = "node_modules/playwright/index.js";
  f.put(pw, f.read(pw).replace('if (!sheet) {', `
    if (!sheet) {
      fs.renameSync("view.png", "earlier.png");
      fs.writeFileSync("view.png", "newer");
  `));
  f.put("view.png", "earlier");
  earlier(f, "view.png");
  const result = f.run("render", ["--sheet", "view.png"]);
  assert.equal(f.read("earlier.png"), "earlier");
  assert.equal(f.read("view.png"), "newer");
  stopped(result, /in the way/);
  clean(f);
});
