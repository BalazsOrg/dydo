import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { test } from "node:test";
import { pathToFileURL } from "node:url";
import { fixture, stopped, succeeds } from "./animatic-fixture.mjs";
import { earlier } from "./animatic-record.mjs";

const long = { SYNTH_OK: "1", WPS: String(20 / 22), EXPECT_FRAMES: "660" };

function scene(t, extra = "") {
  const f = fixture(t);
  f.put("art.png", "art");
  f.put("story.json", JSON.stringify([{ image: "art.png", say: "A line", seconds: 22 }]));
  f.put("tools.mjs", f.read("tools.mjs") + extra + "\nsyncBuiltinESMExports();");
  return f;
}

function loading(t) {
  const f = scene(t);
  f.put("frame.html", "page");
  f.put("story.json", JSON.stringify([{ html: "frame.html", seconds: 1 }]));
  const pw = "node_modules/playwright/index.js";
  f.put(pw, f.read(pw).replace("on() {}", "on(event, fn) { this[event] = fn; }").replace('fail("navigate");',
    'for (const url of JSON.parse(process.env.LOADS)) this.request?.({ url: () => url });'));
  const build = urls => f.run("build", ["--target", "0"], { EXPECT_FRAMES: "30", LOADS: JSON.stringify(urls) });
  return { f, build, page: pathToFileURL(f.file("frame.html")).href };
}

function clean(f) {
  const tree = fs.readdirSync(f.file("."), { recursive: true }).map(name => path.basename(name));
  assert.deepEqual(tree.filter(name => name.startsWith(".animatic-")), []);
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
  earlier(f, "animatic.mp4", "sheet.png");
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
    // The sheet's lock holds every folder directly in the temporary directory: the sheet's and the browser's.
    assert.equal(fs.readdirSync(scratch).length, locked === "sheet" ? 2 : 0);
    const hidden = fs.readdirSync(f.file("."), { recursive: true }).filter(name => path.basename(name).startsWith(".animatic-"));
    assert.deepEqual(hidden.map(name => path.dirname(name)), locked === "voice" ? [path.join("build", "voice")] : []);
  });
}

// Job: trap: DYD-4017, a build with a file in the way loaded the voice model, and could ask for a setup step, before
// it refused.
test("a build refuses files in the way before the voice model loads", t => {
  const f = scene(t);
  const kokoro = "node_modules/kokoro-js/dist/kokoro.cjs";
  f.put(kokoro, f.read(kokoro).replace("async from_pretrained(id) {", '$& fs.appendFileSync("actions", "loaded ");'));
  f.put("sheet.png", "the user's own");
  stopped(f.run("build", ["--target", "0"], long), /Files in the way/);
  assert.equal(f.actions(), "");
});

// The browser leaves what a killed Chromium does: a profile where Playwright makes its folders, linking to a socket
// folder in the temporary directory of Chromium's own environment. Windows gets no link and no socket folder.
const KILLED_BROWSER = `
  const where = require("node:os").tmpdir();
  const profile = fs.mkdtempSync(path.join(where, "playwright_chromiumdev_profile-"));
  if (process.platform !== "win32") {
    const socket = fs.mkdtempSync(path.join(env.TMPDIR, "org.chromium.Chromium."));
    fs.symlinkSync(path.join(socket, "SingletonSocket"), path.join(profile, "SingletonSocket"));
  }`;

// Job: trap: DYD-3926 and DYD-4576, a build that failed or was stopped left the browser's folders in the temporary
// directory. Windows ends a process that signals itself without running it further.
const HANGS = "await new Promise(() => setInterval(() => {}, 1000));";
const signals = process.platform === "win32" && "Windows runs no signal handler";
for (const [when, at, act, code, skip] of [
  ["fails while frames are drawn", "async screenshot({path}) {", 'setImmediate(() => { throw Error("page crashed"); });', 1, false],
  ["is stopped while frames are drawn", "async screenshot({path}) {", 'process.kill(process.pid, "SIGTERM");', 143, signals],
  ["is stopped while the browser starts", KILLED_BROWSER, 'process.kill(process.pid, "SIGTERM");', 143, signals],
]) {
  test(`a build that ${when} leaves no browser folder`, { skip }, t => {
    const f = scene(t);
    const pw = "node_modules/playwright/index.js";
    f.put(pw, f.read(pw).replace("async launch({executablePath}) {", "async launch({executablePath, env = process.env}) {" + KILLED_BROWSER)
      .replace(at, `$& ${act} ${HANGS}`));
    const scratch = f.file("scratch");
    fs.mkdirSync(scratch);
    const result = f.run("build", ["--target", "0"], { ...long, TMPDIR: scratch, TMP: scratch, TEMP: scratch });
    assert.equal(result.status, code, result.output);
    assert.deepEqual(fs.readdirSync(scratch), []);
    clean(f);
  });
}

// Job: trap: DYD-3900, a page that loaded an address naming no local file failed the whole build.
test("a page may load addresses that name no local file", t => {
  const { f, build, page } = loading(t);
  const folder = page.slice(0, page.lastIndexOf("/") + 1);
  const urls = ["file://cdn.example/x.js", folder + "a%2Fb.png", folder + "%zz.png", folder + "%ff.png", page + "/", page + "/logo.png", folder,
    folder + "iVBORw0KGgo/".repeat(900), folder + "missing/logo.png", "file:", "https://cdn.example/x.js", "data:text/plain,x"];
  succeeds(build(urls), /verified: /);
  clean(f);
});
