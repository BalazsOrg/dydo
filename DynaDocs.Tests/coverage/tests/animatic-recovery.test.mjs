import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { test } from "node:test";
import { approval, fixture, model, stopped, succeeds, weights } from "./animatic-fixture.mjs";

const browser = { TEST_BROWSER: "chromium-123" };
const lock = "models/.kokoro-repair.lock";
const link = (file, target, alias) => fs.symlinkSync(file(target), file(alias), "junction");

for (const cache of ["models", "browsers"]) {
  test("trap: DYD-2573, an unchanged alias redirected an approved acquisition. | setup binds the resolved " + cache + " destination including new directories", t => {
    const { file, run, read, hide, actions } = fixture(t);
    const isModel = cache === "models";
    if (isModel) hide(cache);
    const env = isModel ? {} : { ...browser, PLAYWRIGHT_BROWSERS_PATH: file("alias/browsers") };
    for (const dir of ["first", "second"]) fs.mkdirSync(file(dir));
    link(file, "first", "alias");
    if (isModel) {
      fs.mkdirSync(file("first/models"));
      fs.mkdirSync(file("second/models"));
      link(file, "alias/models", "models");
    }
    const problem = isModel ? /Kokoro model/ : /Chromium/;
    const step = approval(run, problem, env);
    assert.ok(!fs.existsSync(file("first/" + cache + (isModel ? "/onnx-community" : ""))));
    hide("alias");
    link(file, "second", "alias");
    const result = run("setup", step, env);
    assert.equal(actions(), "", result.output);
    stopped(result, /approval/);
    const destination = file("second/" + cache);
    assert.ok(result.output.includes(destination), result.output);
    succeeds(run("setup", approval(run, problem, env), env), /check/);
    if (isModel) assert.equal(read("second/" + weights), "restored");
    else assert.equal(read("browser-target"), destination);
    succeeds(run("check", [], env), /Ready/);
  });
}

test("trap: DYD-2573, supporting binaries can escape a stable browser root. | browser setup rejects an ambiguous supporting binary destination", t => {
  const { run, file, actions } = fixture(t);
  const step = approval(run, /Chromium/, browser);
  fs.mkdirSync(file("browsers"));
  fs.mkdirSync(file("elsewhere"));
  link(file, "elsewhere", "browsers/ffmpeg-456");
  stopped(run("setup", step, browser), /destination/i);
  assert.equal(actions(), "");
});

test("trap: DYD-2573, the same browser executable can have a different supporting revision. | browser approval expires on a changed supporting binary revision", t => {
  const { run, put, actions } = fixture(t);
  const step = approval(run, /Chromium/, browser);
  put("node_modules/playwright-core/browsers.json", '{"browsers":[{"name":"chromium","revision":"123"},{"name":"ffmpeg","revision":"789"}]}');
  stopped(run("setup", step, browser), /approval/);
  assert.equal(actions(), "");
});

for (const missing of ["aac", "mp4", "audio stream"]) {
  test("trap: DYD-2573, libx264 alone cannot create a playable narrated MP4. | full readiness rejects missing " + missing + " without blocking standalone stages", t => {
    const { run, actions } = fixture(t);
    const env = missing === "audio stream" ? { EMPTY_AUDIO: "1" } : { MISSING_CODEC: missing };
    succeeds(run("check"), /Ready/);
    for (const verb of ["check", "build"]) stopped(run(verb, [], env), /AAC.*MP4/i);
    succeeds(run("say", ["--engine", "espeak"], env), /sample.wav/);
    succeeds(run("render", [], env), /rendered/);
    assert.equal(actions(), "");
  });
}

function interrupt(t, point) {
  const f = fixture(t);
  f.put(weights, "corrupt");
  f.put(model + "/notes", "unrelated");
  const approved = approval(f.run, /invalid ONNX/);
  const result = f.run("setup", approved, { INTERRUPT: point });
  assert.equal(result.status, 72, result.output);
  return { ...f, approved };
}

for (const point of ["before", "moved", "published"]) {
  test("trap: DYD-2573, interruption strands a lock and sometimes the old bundle. | model recovery is local and separately approved after interruption at " + point, t => {
    const { run, file, read, approved, actions } = interrupt(t, point);
    const recover = approval(run, /recover/i);
    assert.notDeepEqual(recover, approved);
    stopped(run("setup", approved), /recover/i);
    assert.equal(fs.existsSync(file(model)), point !== "moved");
    assert.ok(fs.existsSync(file(lock)));
    succeeds(run("setup", recover), /check/);
    assert.equal(read(model + "/notes"), "unrelated");
    assert.ok(!fs.existsSync(file(lock)));
    assert.equal(actions(), "download ");
    if (point !== "published") {
      assert.equal(read(weights), "corrupt");
      stopped(run("setup", approved), /approval/);
      assert.equal(actions(), "download ");
      succeeds(run("setup", approval(run, /invalid ONNX/)), /check/);
    }
    succeeds(run("check"), /Ready/);
    assert.equal(read(weights), "restored");
  });
}

test("trap: DYD-2573, a failed writer may have been superseded. | model recovery keeps a newer bundle and retains the previous one", t => {
  const { run, file, read, put, actions } = interrupt(t, "moved");
  const recovery = approval(run, /recover/i);
  put(weights, "newer");
  put(model + "/notes", "later");
  stopped(run("setup", recovery), /approval/);
  const result = run("setup", approval(run, /recover/i));
  succeeds(result, /check/);
  assert.equal(read(weights), "newer");
  assert.equal(read(model + "/notes"), "later");
  const saved = fs.readdirSync(file("models")).find(name => name.startsWith(".kokoro-recovered-"));
  assert.ok(saved, result.output);
  assert.ok(result.output.includes(path.join(file("models"), saved)), result.output);
  assert.equal(read("models/" + saved + "/previous/notes"), "unrelated");
  assert.equal(actions(), "download ");
});

test("trap: DYD-2573, missing or unverifiable owner data must not be treated as stale. | model recovery leaves an uncertain owner and its contents alone", t => {
  const { run, put, read, actions } = fixture(t);
  put(weights, "corrupt");
  const step = approval(run, /invalid ONNX/);
  put(lock + "/unknown", "keep");
  for (const verb of ["check", "setup"]) {
    const result = run(verb, step);
    stopped(result, /ownership.*inspect/i);
    assert.doesNotMatch(result.output, /setup --approved/);
  }
  assert.equal(read(lock + "/unknown"), "keep");
  assert.equal(actions(), "");
});

for (const stage of ["speech", "render"]) {
  test("trap: DYD-2573, the pipeline gate hid an unrelated standalone recovery step. | standalone " + stage + " recovery works without the video encoder", t => {
    const { run, hide, actions } = fixture(t);
    const speech = stage === "speech";
    const flags = ["--stage", stage];
    const env = { NO_X264: "1" };
    if (speech) {
      hide(weights);
      hide("node_modules/playwright");
    } else {
      env.TEST_BROWSER = browser.TEST_BROWSER;
      hide("node_modules/kokoro-js");
    }
    stopped(run(speech ? "say" : "render", [], env), new RegExp("check --stage " + stage));
    const selected = (verb, extra, environment) => run(verb, [...flags, ...extra], environment);
    const step = approval(selected, speech ? /Kokoro/ : /Chromium/, env);
    succeeds(selected("setup", step, env), /check/);
    succeeds(selected("check", [], env), new RegExp("Ready for " + stage));
    stopped(run("check", [], env), /libx264/);
    assert.equal(actions(), speech ? "download " : "browser ");
  });
}

test("trap: DYD-2573, a local npm prefix can contain a redirected install tree. | npm stops before writing through a redirected node_modules", t => {
  const { file, hide, run, actions } = fixture(t);
  hide("node_modules");
  const approved = approval(run, /playwright/);
  fs.mkdirSync(file("external"));
  link(file, "external", "node_modules");
  stopped(run("setup", approved), /destination/);
  assert.equal(actions(), "");
  assert.ok(!fs.existsSync(file("package.json")));
});

for (const source of ["environment", "configuration"]) {
  test("trap: DYD-2582, npm inherited cache and log paths outside the disclosed project. | npm cache and logs stay local despite changed " + source, t => {
    const { run, hide, file, read, actions } = fixture(t);
    hide("node_modules/shiki");
    const approved = approval(run, /shiki/);
    const cache = file(".npm-cache");
    const logs = path.join(cache, "_logs");
    const report = run("check");
    stopped(report, /shiki/);
    assert.ok(report.output.includes(cache) && report.output.includes(logs), report.output);
    assert.ok(!fs.existsSync(cache));
    const env = source === "environment" ? {
      npm_config_cache: file("outside-cache"), NPM_CONFIG_CACHE: file("upper-cache"),
      NPM_CONFIG_LOGS_DIR: file("outside-logs"), "npm_config_logs-dir": file("other-logs"),
    } : {};
    succeeds(run("setup", approved, env), /check/);
    const storage = JSON.parse(read("npm-storage"));
    assert.equal(storage.cache.target, cache);
    assert.equal(storage.logs.target, logs);
    assert.ok(storage.cache.inherited.every(value => value === cache));
    assert.ok(storage.logs.inherited.every(value => value === logs));
    assert.equal(actions(), "npm ");
  });
}

for (const redirect of [".npm-cache", ".npm-cache/_logs", ".npm-cache/_cacache/content-v2"]) {
  test("trap: DYD-2582, the approved directory itself or a nested npm path can redirect writes. | npm cache rejects a redirect at " + redirect + " before writes", t => {
    const { run, hide, file, actions } = fixture(t);
    hide("node_modules/shiki");
    const approved = approval(run, /shiki/);
    fs.mkdirSync(file("external"));
    fs.mkdirSync(path.dirname(file(redirect)), { recursive: true });
    link(file, "external", redirect);
    stopped(run("setup", approved), /npm.*destination/i);
    assert.equal(actions(), "");
    assert.ok(!fs.existsSync(file("package.json")));
  });
}

test("trap: DYD-2582, the previous bundle survived but its empty parent had disappeared. | model parent is recreated only during approved local recovery", t => {
  const { run, hide, file, read, approved, actions } = interrupt(t, "moved");
  const parent = path.dirname(model);
  hide(parent);
  const recovery = approval(run, /recover/i);
  stopped(run("setup", approved), /recover/i);
  assert.ok(!fs.existsSync(file(parent)));
  assert.equal(read(lock + "/previous/notes"), "unrelated");
  succeeds(run("setup", recovery), /check/);
  assert.equal(read(weights), "corrupt");
  assert.equal(read(model + "/notes"), "unrelated");
  assert.ok(!fs.existsSync(file(lock)));
  assert.equal(actions(), "download ");
});

test("trap: DYD-2582, accepting a new symlink while restoring redirects the saved bundle. | model parent recovery refuses a new redirect and keeps its backup", t => {
  const { run, hide, file, read, actions } = interrupt(t, "moved");
  const parent = path.dirname(model);
  hide(parent);
  const recovery = approval(run, /recover/i);
  fs.mkdirSync(file("unrelated"));
  link(file, "unrelated", parent);
  stopped(run("setup", recovery), /model directory/);
  assert.equal(read(lock + "/previous/notes"), "unrelated");
  assert.deepEqual(fs.readdirSync(file("unrelated")), []);
  assert.equal(actions(), "download ");
});

test("trap: DYD-2582, a build-capable ffmpeg may omit the lavfi input device. | full readiness does not require the lavfi input device", t => {
  const { run, actions } = fixture(t);
  succeeds(run("check", [], { MISSING_CODEC: "lavfi" }), /Ready/);
  assert.equal(actions(), "");
});

for (const inherited of ["missing", "overridden"]) {
  test("trap: DYD-2588, a CPU package approval could trigger a CUDA download. | CPU setup skips CUDA when the original setting is " + inherited, t => {
    const { run, hide, actions, read } = fixture(t);
    hide("node_modules/shiki");
    const approved = approval(run, /shiki/, { npm_config_onnxruntime_node_install_cuda: "skip" });
    const env = { TEST_ORT: "12" };
    if (inherited === "overridden") Object.assign(env, {
      ONNXRUNTIME_NODE_INSTALL_CUDA: "12", NPM_CONFIG_ONNXRUNTIME_NODE_INSTALL_CUDA: "12",
      npm_config_onnxruntime_node_install_cuda: "11", "npm_config_onnxruntime-node-install-cuda": "12",
      ONNXRUNTIME_NODE_INSTALL: "cuda12", npm_config_onnxruntime_node_install: "cuda12",
    });
    succeeds(run("setup", approved, env), /check/);
    assert.equal(actions(), "npm ");
    assert.deepEqual(JSON.parse(read("ort-settings")), { direct: "skip", fromNpm: "skip" });
    hide(".animatic-packages-1/node_modules/shiki");
    stopped(run("check", [], env), /CPU.*skip.*CUDA/i);
    assert.equal(actions(), "npm ");
  });
}

test("trap: DYD-2588, optional source generators prevented a working renderer from building. | production media tools build without source generators", t => {
  const { run, file, actions } = fixture(t);
  const env = { MISSING_MEDIA: "generators" };
  const flags = ["--engine", "espeak", "--target", "0"];
  const before = fs.readdirSync(file("."));
  succeeds(run("check", flags, env), /Ready/);
  assert.deepEqual(fs.readdirSync(file(".")), before);
  succeeds(run("build", flags, env), /verified/);
  assert.equal(actions(), "");
});

for (const missing of ["concat", "png", "wav", "setsar", "format=yuv420p", "fps=30", "ssim", "volumedetect"]) {
  test("trap: DYD-2588, a synthetic MP4 alone missed the actual input and verification paths. | production media readiness rejects missing " + missing, t => {
    const { run, actions } = fixture(t);
    const env = { MISSING_MEDIA: missing };
    for (const verb of ["check", "build"]) stopped(run(verb, [], env), /ffmpeg/i);
    succeeds(run("check", ["--stage", "render"], env), /Ready for render/);
    if (missing === "wav") {
      stopped(run("check", ["--stage", "speech"], env), /ffmpeg.*WAV/i);
      succeeds(run("check", ["--stage", "speech", "--engine", "sapi"], env), /Ready for speech/);
    } else succeeds(run("check", ["--stage", "speech"], env), /Ready for speech/);
    assert.equal(actions(), "");
  });
}

test("trap: DYD-2593, npm can run unrelated install scripts from an existing manifest. | package repair disables lifecycle downloads despite changed npm settings", t => {
  const { run, hide, put, actions, read, file } = fixture(t);
  const manifest = JSON.stringify({
    dependencies: { puppeteer: "24.0.0" },
    scripts: { postinstall: "fetch-extra-tools" },
  });
  put("package.json", manifest);
  put("node_modules/puppeteer/index.js", "existing unrelated package");
  hide("node_modules/shiki");
  const approved = approval(run, /shiki/, { npm_config_ignore_scripts: "true" });
  assert.equal(actions(), "");
  put(".npmrc", "ignore-scripts=false\n");
  const env = {
    npm_config_ignore_scripts: "false", NPM_CONFIG_IGNORE_SCRIPTS: "false",
    PUPPETEER_CACHE_DIR: file("other-browser-cache"), TEST_ORT: "12",
  };
  succeeds(run("setup", approved, env), /check/);
  assert.equal(actions(), "npm ");
  assert.equal(read("node_modules/puppeteer/index.js"), "existing unrelated package");
  assert.ok(!fs.existsSync(env.PUPPETEER_CACHE_DIR));
  assert.deepEqual(JSON.parse(read("ort-settings")), { direct: "skip", fromNpm: "skip" });
  succeeds(run("check", [], env), /Ready/);
  succeeds(run("render", [], env), /rendered/);
  hide(".animatic-packages-1/node_modules/shiki");
  stopped(run("check", [], env), /lifecycle scripts are disabled/i);
  assert.equal(actions(), "npm ");
});

for (const missing of ["pipe:", "frag_keyframe", "empty_moov", "+faststart"]) {
  test("trap: DYD-2593, seekable faststart works without pipe or fragmented MP4 support. | seekable media readiness with no " + missing, t => {
    const { run, file, actions, read } = fixture(t);
    const scratch = file("scratch");
    fs.mkdirSync(scratch);
    const env = {
      MISSING_MEDIA: missing, TMPDIR: scratch, TMP: scratch, TEMP: scratch, PROBE_ROOT: scratch,
      WPS: "20", EXPECT_FRAMES: "39", // 1 second of speech and a 0.3 second gap at 30 fps.
    };
    const flags = ["--engine", "espeak", "--target", "0"];
    const before = fs.readdirSync(file("."));
    const check = run("check", flags, env);
    assert.deepEqual(fs.readdirSync(file(".")), before);
    assert.deepEqual(fs.readdirSync(scratch), []);
    if (missing === "+faststart") {
      stopped(check, /ffmpeg/);
      stopped(run("build", flags, env), /ffmpeg/);
      succeeds(run("check", ["--stage", "speech"], env), /Ready for speech/);
      assert.ok(!fs.existsSync(file("animatic.mp4")));
    } else {
      succeeds(check, /Ready/);
      const built = run("build", flags, env);
      succeeds(built, /verified:/);
      assert.match(built.output, /no warnings/);
      assert.equal(read("animatic.mp4"), "video");
    }
    assert.deepEqual(fs.readdirSync(scratch), []);
    assert.equal(actions(), "");
  });
}

test("edge: a failed encoder can leave a partial MP4, or verification can fail after encoding. | seekable probe cleans up partial and rejected media without touching other files", t => {
  const { run, put, file, read, actions } = fixture(t);
  const scratch = file("scratch");
  put("scratch/sample.mp4", "unrelated");
  for (const failure of [{ NO_X264: "1" }, { EMPTY_AUDIO: "1" }, { MISSING_MEDIA: "volumedetect" }]) {
    const env = { TMPDIR: scratch, TMP: scratch, TEMP: scratch, PROBE_ROOT: scratch, ...failure };
    stopped(run("check", [], env), /ffmpeg/);
    assert.deepEqual(fs.readdirSync(scratch), ["sample.mp4"]);
    assert.equal(read("scratch/sample.mp4"), "unrelated");
  }
  assert.equal(actions(), "");
});

test("trap: DYD-3710, Playwright skips a marked revision, so an approved install restored nothing. | approved setup restores a lost Chromium executable that Playwright still marks installed", t => {
  const { run, put, file } = fixture(t);
  const marker = "browsers/chromium-123/INSTALLATION_COMPLETE";
  const shell = "browsers/chromium_headless_shell-123/INSTALLATION_COMPLETE";
  put(marker, "");
  put(shell, "");
  const approved = approval(run, /stale installation marker/, browser);
  assert.ok(fs.existsSync(file(marker)));
  succeeds(run("setup", approved, browser), /check/);
  succeeds(run("check", [], browser), /Ready/);
  assert.ok(fs.existsSync(file(shell)));
});
