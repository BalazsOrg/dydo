import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { test } from "node:test";
import { pathToFileURL } from "node:url";
import { fixture, stopped, succeeds } from "./animatic-fixture.mjs";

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

// Job: trap: DYD-3862, Kokoro's phonemizer rethrows every uncaught error, which printed its code and skipped the cleanup.
// DYD-3898, a thrown value that is no ordinary Error printed no cause.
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

// Job: trap: DYD-3927, a folder that could not be removed replaced the reason a stage failed.
test("a stage that fails names its own cause when its folder is locked", t => {
  const f = scene(t, `
    const remove = fs.rmSync;
    fs.rmSync = (dir, options) => {
      if (path.dirname(dir) === process.env.TMPDIR && fs.existsSync("drawing")) throw Error("busy");
      remove(dir, options);
    };`);
  const pw = "node_modules/playwright/index.js";
  f.put(pw, f.read(pw).replace('fail("navigate");', 'if (sheet) { fs.writeFileSync("drawing", ""); throw Error("the sheet broke"); }'));
  fs.mkdirSync(f.file("scratch"));
  const env = { TMPDIR: f.file("scratch"), TMP: f.file("scratch"), TEMP: f.file("scratch") };
  stopped(f.run("build", ["--target", "0"], { ...long, ...env }), /^animatic: the sheet broke$/m);
  clean(f);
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

function loading(t) {
  const f = scene(t);
  f.put("frame.html", "page");
  f.put("story.json", JSON.stringify([{ html: "frame.html", seconds: 1 }]));
  const pw = "node_modules/playwright/index.js";
  f.put(pw, f.read(pw).replace("on() {}", "on(event, fn) { this[event] = fn; }").replace('fail("navigate");',
    'for (const url of JSON.parse(process.env.LOADS)) this.request?.({ url: () => url });'));
  const build = (urls, sheet) => f.run("build", ["--target", "0", "--sheet", sheet], { EXPECT_FRAMES: "30", LOADS: JSON.stringify(urls) });
  return { f, build, page: pathToFileURL(f.file("frame.html")).href };
}

// Job: trap: DYD-3900, a page that loaded an address naming no local file failed the whole build.
test("a page may load addresses that name no local file", t => {
  const { f, build, page } = loading(t);
  const folder = page.slice(0, page.lastIndexOf("/") + 1);
  const urls = ["file://cdn.example/x.js", folder + "a%2Fb.png", folder + "%zz.png", folder + "%ff.png", page + "/", page + "/logo.png", folder,
    folder + "iVBORw0KGgo/".repeat(900), folder + "missing/logo.png", "file:", "https://cdn.example/x.js", "data:text/plain,x"];
  succeeds(build(urls, "sheet.png"), /verified: /);
  clean(f);
});

// Job: trap: DYD-3903, an output loaded through another spelling of its address was replaced.
for (const [spelling, name, respell] of [
  ["its plain address", "logo.png", url => url],
  ["a loopback address", "logo.png", url => url.replace("file://", "file://127.0.0.1")],
  ["a loopback name with a query", "logo.png", url => url.replace("file://", "file://a.localhost") + "?v=1#top"],
  ["a bare percent sign", "100%.png", url => url.replace("%25", "%")],
  ["an escaped slash kept in its name", "a%2Fb.png", url => url.replace("%252F", "%2F")],
]) {
  test("a page that loads an output through " + spelling + " stops the build", t => {
    const { f, build, page } = loading(t);
    f.put(name, "the user's logo");
    const url = respell(page.replace("frame.html", encodeURIComponent(name)));
    stopped(build([url], name), /Output collision/);
    assert.equal(f.read(name), "the user's logo");
    clean(f);
  });
}
