#!/usr/bin/env node
// The default animatic pipeline: frames -> PNG (Playwright), lines -> speech
// (the machine's built-in voice, else Kokoro), PNG + speech -> MP4 (ffmpeg,
// constant 30fps H.264, so it plays in any player and survives upload).
//
//   node animatic.mjs check [--stage speech|render] [--engine kokoro]
//   node animatic.mjs setup --approved <step> [--stage speech|render] [--engine kokoro]
//   node animatic.mjs say "<one line>" [-o sample.wav]
//   node animatic.mjs build <storyboard.json> [-o animatic.mp4] [--target 90] [--sheet sheet.png]
//   node animatic.mjs estimate <storyboard.json> [--target 90]
//   node animatic.mjs render <storyboard.json> [--sheet sheet.png]
//   node animatic.mjs screenshot <url> -o frame.png
//   node animatic.mjs speak  <storyboard.json>
//   node animatic.mjs stitch <storyboard.json> [-o animatic.mp4] [--gap 0.3]
//
// --to <folder>, on build, render, speak and stitch: puts build/, movie and sheet there.
//
// Voice flags, on any verb: --engine say|sapi|espeak-ng|espeak|kokoro,
// --voice <name>, --tts-command "<cmd>". Style flag, on build and render:
// --css <file>, a stylesheet layered over kit/house.css for generated frames.
//
// Check locally with the chosen flags. Only setup --approved <step> may install or
// download dependencies, after the user approves the changes for this run.
//
// `build` is the one to run. It checks the plan against --target (default
// 90s; --target 0 skips it), renders and voices, stitches, verifies
// the MP4 and prints one report. The other verbs are its stages.
//
// A storyboard is a JSON array, one entry per moment, in playback order.
// Paths are relative to the storyboard file:
//
//   { "say": "spoken line", "frame": { "type": "code", ... } }   a generated frame (FRAMES.md)
//   { "say": "spoken line", "lit": 42 }                         a Reveal of the frame before
//   { "say": "spoken line", "html": "frames/01.html" }          your own page (kit/README.md)
//   { "say": "spoken line", "image": "shots/02.png" }           your own frame, any size (letterboxed)
//   { "audio": "takes/03.wav", "html": "frames/03.html" }        your own speech
//   { "seconds": 2, "image": "end.png" }                         a silent hold
//
// Everything generated lands in `build/` beside the storyboard or in --to.
// Dependencies live in one shared folder, $ANIMATIC_HOME (default
// ~/.cache/animatic), so every project reuses one install and one model.

import fs from "node:fs";
import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";
import { fitInPage, frameHtml } from "./frames.mjs";
import { HOME, packageHome, flags, verb, storyboardArg, die, sha, ttsKey, prepare as prepareTools, launchBrowser } from "./toolchain.mjs";
import { pool, wordCount, synthAll, voiceLabel, duration, DEFAULT_RATE, measuredRate } from "./speech.mjs";
import { guardImports, codeHome } from "./dependency-scope.mjs";
import { checkJobParent, checkNativeSpeech } from "./native-speech.mjs";
import { outputs, planOutputs, voiceStage } from "./outputs.mjs";
import { withScratch } from "./media.mjs";
import { playbackSeconds, stitch, verify } from "./stitch.mjs";

const SKILL = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const WIDTH = 1920;
const HEIGHT = 1080;
const PAGES = 4;

async function prepare() {
  await checkNativeSpeech();
  return prepareTools();
}

// ---------------------------------------------------------------- storyboard

const FRAME_KEYS = ["lit", "show"];

// An entry with no frame of its own is a Reveal: it holds the frame before,
// with its own "lit" and "show". An entry with a frame is a Cut.
const readEntries = () => {
  if (!storyboardArg) die(`usage: animatic.mjs ${verb} <storyboard.json>`);
  const file = path.resolve(storyboardArg);
  let entries;
  try {
    entries = JSON.parse(fs.readFileSync(file, "utf8"));
  } catch (e) {
    die(`cannot read ${file}: ${e.message}`);
  }
  if (!Array.isArray(entries) || entries.length === 0) die("the storyboard must be a non-empty JSON array");
  return entries;
};

const readStoryboard = (entries = readEntries()) => {
  const dir = path.dirname(path.resolve(storyboardArg));
  const build = path.join(flags.to === undefined ? dir : path.resolve(String(flags.to)), "build");
  const at = (p) => (p === undefined ? undefined : path.resolve(dir, p));
  let prev;
  const moments = entries.map((e, i) => {
    const n = i + 1;
    const where = `entry ${n}`;
    const own = [e.frame, e.html, e.image].filter((x) => x !== undefined).length;
    if (own > 1) die(`${where}: give one of "frame", "html" or "image"`);
    if (!own && !prev) die(`${where}: the first entry needs a "frame", "html" or "image"`);
    if (e.say === undefined && e.audio === undefined && e.seconds === undefined) die(`${where}: give "say", "audio" or "seconds"`);
    const base = own ? { spec: e.frame, html: at(e.html), image: at(e.image) } : { spec: prev.spec, html: prev.html, image: prev.image };
    let spec = base.spec;
    const overrides = Object.fromEntries(FRAME_KEYS.filter((k) => k in e).map((k) => [k, e[k]]));
    if (Object.keys(overrides).length) {
      if (!spec) die(`${where}: "lit" and "show" work on a generated "frame" only`);
      spec = { ...spec, ...overrides };
    }
    const m = {
      n,
      cut: !!own,
      say: e.say,
      spec,
      html: base.html,
      image: base.image,
      audio: at(e.audio),
      seconds: e.seconds,
      png: path.join(build, `${String(n).padStart(2, "0")}.png`),
    };
    for (const p of [m.html, m.image, m.audio]) if (p && !fs.existsSync(p)) die(`${where}: no such file ${p}`);
    prev = m;
    return m;
  });
  const sb = { dir, build, moments };
  planOutputs(sb, path.join(SKILL, "kit", "house.css"));
  return sb;
};

// ---------------------------------------------------------------- lines

// What the voice would read literally: code punctuation, paths, markdown.
const lintSay = (say) => {
  if (!say) return null;
  const hit = say.match(/[`*_\\/{}[\]<>#=|~^]|[A-Za-z]\.[A-Za-z]|--\w|https?:/);
  return hit ? hit[0] : null;
};

// ---------------------------------------------------------------- render

// house.css, then the user's own stylesheet (--css) over it.
const CSS = () => {
  const house = fs.readFileSync(path.join(SKILL, "kit", "house.css"), "utf8");
  if (flags.css === undefined) return house;
  const own = path.resolve(String(flags.css));
  if (!fs.existsSync(own)) die(`--css: no such file ${own}`);
  return `${house}\n${fs.readFileSync(own, "utf8")}`;
};

async function framePage(m, dir, css, warnings) {
  if (m.image) {
    // Any size in, 1920x1080 out: fitted whole, letterboxed on the ground.
    const img = fs.readFileSync(m.image);
    const ext = path.extname(m.image).toLowerCase();
    const type = ({ ".jpg": "jpeg", ".jpeg": "jpeg", ".webp": "webp", ".gif": "gif" })[ext] ?? "png";
    m.page = `<!doctype html><html><head><style>${css}</style></head><body style="margin:0"><div class="frame">` +
      `<img src="data:image/${type};base64,${img.toString("base64")}" style="width:100%;height:100%;object-fit:contain;display:block"></div></body></html>`;
    m.raw = true;
  } else if (m.spec) {
    try {
      const home = packageHome("shiki");
      const highlight = await codeHome(home, m.spec, verb === "render", warnings);
      const { html, warns } = await frameHtml(m.spec, { dir, home: highlight, css });
      m.page = html;
      for (const w of warns) warnings.push(`${m.n}: ${w}`);
    } catch (e) {
      die(`entry ${m.n}: ${e.message}`);
    }
  }
}

async function shoot(browser, { m, key }, cache, warnings, notes) {
  const page = await browser.newPage({ viewport: { width: WIDTH, height: HEIGHT } });
  outputs.watch(page, m);
  const errors = [];
  page.on("pageerror", (e) => errors.push(e.message));
  if (m.page) await page.setContent(m.page, { waitUntil: "load" });
  else await page.goto(pathToFileURL(m.html).href, { waitUntil: "load", timeout: 30000 });
  await page.evaluate(() => document.fonts.ready);
  if (m.raw) {
    await page.screenshot({ path: m.png });
    await page.close();
    cache[m.finalPng] = { key, local: m.localAssets, warnings: [], fixes: [] };
    return;
  }
  const { fixes, warns: fitWarns } = await page.evaluate(fitInPage);
  // Content cut off by an overflow:hidden box is the commonest broken frame;
  // two lit things on one frame is the commonest unclear one.
  const { cut, lit } = await page.evaluate(() => {
    const cut = [];
    for (const el of document.querySelectorAll("body *")) {
      const s = getComputedStyle(el);
      if (s.overflowX !== "hidden" && s.overflowY !== "hidden") continue;
      const name = `${el.tagName.toLowerCase()}${el.className ? "." + String(el.className).trim().split(/\s+/).join(".") : ""}`;
      if (el.scrollHeight > el.clientHeight + 4) cut.push(`${name} (${el.scrollHeight - el.clientHeight}px cut at the bottom)`);
      // An ellipsis box (a file tree entry, a URL bar) clips on purpose.
      if (s.textOverflow !== "ellipsis" && el.scrollWidth > el.clientWidth + 4) cut.push(`${name} (${el.scrollWidth - el.clientWidth}px cut at the right)`);
    }
    // Adjacent lit lines (one statement over three lines) are one thing.
    const shown = [...document.querySelectorAll(".here, .spot, .node.lit, li.lit")].filter((el) => getComputedStyle(el).visibility !== "hidden");
    const lit = shown.filter((el) => !shown.includes(el.previousElementSibling)).length;
    return { cut, lit };
  });
  await page.screenshot({ path: m.png });
  await page.close();
  const warns = [...fitWarns];
  if (errors.length) warns.push(`page error: ${errors[0]}`);
  for (const c of cut) warns.push(`overflow, content cut in ${c}`);
  if (lit > 1) warns.push(`${lit} things lit; light one, or split the moment`);
  cache[m.finalPng] = { key, local: m.localAssets, warnings: warns, fixes };
  for (const w of warns) warnings.push(`${m.n}: ${w}`);
  for (const f of fixes) notes.push(`${m.n}: ${f}`);
}

// Every page in one browser, a few at a time. A frame whose page has not
// changed since the last render keeps its PNG.
const render = async ({ dir, build, moments }) => {
  const css = CSS();
  const warnings = [];
  const notes = [];
  const cacheFile = path.join(build, "frames.json");
  let cache = {};
  try {
    cache = JSON.parse(fs.readFileSync(cacheFile, "utf8"));
  } catch {}
  const todo = [];
  for (const m of moments) {
    await framePage(m, dir, css, warnings);
    const key = m.page ? sha(m.page) : sha(fs.readFileSync(m.html, "utf8") + css + m.html);
    // HTML subresources can change independently of the page's own bytes.
    if (!m.html && cache[m.png]?.local === false && cache[m.png].key === key && fs.existsSync(m.png)) {
      for (const w of cache[m.png].warnings) warnings.push(`${m.n}: ${w}`);
      for (const f of cache[m.png].fixes) notes.push(`${m.n}: ${f}`);
      continue;
    }
    m.finalPng = m.png;
    m.png = outputs.stage(m.png);
    todo.push({ m, key });
  }
  const browser = await launchBrowser();
  try {
    await pool(todo, PAGES, job => shoot(browser, job, cache, warnings, notes));
    fs.writeFileSync(outputs.stage(cacheFile), JSON.stringify(cache, null, 2));
    if (flags.sheet) await sheet(browser, moments, outputs.stage(path.resolve(String(flags.sheet))));
  } finally {
    await browser.close();
  }
  console.log(`rendered ${todo.length} frame${todo.length === 1 ? "" : "s"} (${moments.length - todo.length} unchanged)`);
  return { warnings, notes };
};

// A contact sheet: every frame, numbered, in order, Cuts marked. One image
// to judge a run.
const sheet = async (browser, moments, out) => {
  const tiles = moments
    .map((m) => {
      const src = fs.existsSync(m.png) ? pathToFileURL(m.png).href : "";
      const line = (m.say ?? "").replace(/&/g, "&amp;").replace(/</g, "&lt;");
      return `<figure${m.cut ? ' class="cut"' : ""}><img src="${src}"><figcaption><b>${m.n}${m.cut ? " CUT" : ""}</b> ${line}</figcaption></figure>`;
    })
    .join("");
  const html = `<!doctype html><style>
    body{margin:0;background:#222;font:16px/1.3 system-ui,sans-serif;color:#ddd}
    main{display:grid;grid-template-columns:repeat(4,480px);gap:16px;padding:16px}
    figure{margin:0;border-top:4px solid transparent} figure.cut{border-top-color:#fbbf24}
    img{width:480px;height:270px;display:block;background:#000;object-fit:contain}
    figcaption{padding:6px 2px;height:3.9em;overflow:hidden} b{color:#fbbf24;margin-right:6px}
  </style><main>${tiles}</main>`;
  await withScratch(async dir => {
    const tmp = path.join(dir, "sheet.html");
    fs.writeFileSync(tmp, html);
    const page = await browser.newPage({ viewport: { width: 4 * 480 + 5 * 16, height: 400 } });
    try {
      await page.goto(pathToFileURL(tmp).href, { waitUntil: "load" });
      await page.screenshot({ path: out, fullPage: true });
    } finally {
      await page.close();
    }
  });
};

// ---------------------------------------------------------------- estimate

// Use the requested takes when the voice has no measured rate yet.
const plan = (entries, takes) => {
  const measured = measuredRate(ttsKey());
  const rate = measured ?? DEFAULT_RATE;
  const gap = Number(flags.gap ?? 0.3);
  const target = flags.target === undefined ? 90 : Number(flags.target);
  const rows = entries.map((e, i) => {
    const say = e.say ?? e.note;
    const seconds = takes
      ? playbackSeconds(e.seconds ?? duration(takes[i].audio) + gap)
      : e.seconds ?? wordCount(say) / rate + gap;
    return { n: i + 1, cut: !!(e.frame || e.html || e.image), say, seconds };
  });
  const total = rows.reduce((s, r) => s + r.seconds, 0);
  const warnings = [];
  for (const r of rows) if (r.seconds > 15.5) warnings.push(`${r.n}: ~${r.seconds.toFixed(1)}s on one frame; split it`);
  for (const r of rows) {
    const hit = lintSay(entries[r.n - 1].say);
    if (hit) warnings.push(`${r.n}: the voice will read "${hit}" literally; respell it as spoken`);
  }
  // Within 10% of the target is a fair plan; past it, the overrun is real.
  const over = target > 0 && total > target * 1.1;
  if (over) warnings.push(`over the ${target}s target by about ${Math.round(total - target)}s: cut moments`);
  return { rows, total, rate, measured, target, over, warnings, timed: !!takes };
};

const printPlan = (p) => {
  for (const r of p.rows) console.log(`${String(r.n).padStart(3)} ${r.cut ? "C" : " "} ~${r.seconds.toFixed(1).padStart(4)}s  ${(r.say ?? "(silent)").slice(0, 80)}`);
  const timing = p.timed ? "from the recorded audio" : `at ${p.rate.toFixed(2)} words/s (${p.measured ? "measured for this voice" : "estimated for this voice"})`;
  console.log(`\n${p.rows.length} moments, ${p.rows.filter((r) => r.cut).length} Cuts, about ${Math.round(p.total)}s ${timing}${p.target > 0 && !p.over ? `, within the ${p.target}s target` : ""}`);
  for (const w of p.warnings) console.warn(`WARN ${w}`);
};

// ---------------------------------------------------------------- build

async function planBuild(entries) {
  let p = plan(entries);
  if (!flags.force && (p.warnings.some(w => /literally/.test(w)) || (p.measured && p.over))) {
    printPlan(p);
    die("fix the plan first (the WARN lines above). Nothing was rendered or voiced", 2);
  }
  const sb = readStoryboard(entries);
  await prepare();
  if (!flags.force && !p.measured && p.target > 0) {
    await voiceStage(sb);
    p = plan(entries, sb.moments);
    if (p.over) {
      printPlan(p);
      die("shorten the plan before rendering. Narration is cached", 2);
    }
  }
  return { sb, p };
}

const build = async () => {
  const t0 = Date.now();
  const { sb, p } = await planBuild(readEntries());
  const stages = await Promise.allSettled([render(sb), p.timed ? undefined : voiceStage(sb)]);
  for (const stage of stages) if (stage.status === "rejected") throw stage.reason;
  const { warnings, notes } = stages[0].value;
  const st = await stitch(sb);
  const v = await verify(st);
  const mb = fs.statSync(st.movie).size / 1e6;
  outputs.publish();
  for (const s of st.timeline) console.log(`${String(s.n).padStart(3)} ${s.cut ? "C" : " "} ${s.seconds.toFixed(1).padStart(5)}s  ${(s.say ?? "(silent)").slice(0, 90)}`);
  const cuts = st.timeline.filter((s) => s.cut).length;
  console.log(`\n${st.timeline.length} moments, ${cuts} Cuts, ${st.total.toFixed(1)}s, ${mb.toFixed(1)}MB -> ${st.out}`);
  console.log(`sheet -> ${path.resolve(String(flags.sheet))}`);
  console.log(`verified: ${v.summary}`);
  for (const n of notes) console.log(`fit ${n}`);
  const late = [...warnings, ...p.warnings, ...v.problems];
  for (const s of st.timeline) if (s.say && s.seconds > 15.5) late.push(`${s.n}: ${s.seconds.toFixed(1)}s of speech on one frame; split it into two moments`);
  if (mb > 10) late.push("over 10MB: GitHub's free-plan upload limit for videos in comments and PR bodies");
  for (const w of [...new Set(late)]) console.warn(`WARN ${w}`);
  console.log(`built in ${((Date.now() - t0) / 1000).toFixed(1)}s${late.length ? "" : ", no warnings"}`);
};

// ---------------------------------------------------------------- main

const verbs = {
  check: async () => {
    await prepare();
    if (flags.stage === "render") await codeHome(packageHome("shiki"), { type: "code", lang: "js" }, true);
    console.log(`Ready${flags.stage ? " for " + flags.stage : ""}. Dependencies are in ${HOME}.`);
  },
  setup: async () => {
    const step = await prepare();
    if (!step) die("No matching setup step. Run check with the current flags.");
    console.log(`${step} step complete. Run check again with the same flags.`);
  },
  build,
  estimate: async () => printPlan(plan(readEntries())),
  screenshot: async () => {
    if (!storyboardArg || typeof flags.o !== "string") die("usage: animatic.mjs screenshot <url> -o frame.png");
    const out = path.resolve(flags.o);
    if (fs.existsSync(out)) die(`${out} exists. Move it, or choose another -o path.`);
    outputs.plan([], [out]);
    await prepare();
    const browser = await launchBrowser();
    try {
      const page = await browser.newPage({ viewport: { width: WIDTH, height: HEIGHT } });
      await page.goto(storyboardArg, { waitUntil: "load" });
      await page.screenshot({ path: outputs.stage(out) });
    } finally {
      await browser.close();
    }
    outputs.publish();
    console.log(`screenshot -> ${flags.o}`);
  },
  render: async () => {
    const sb = readStoryboard();
    await prepare();
    const { warnings, notes } = await render(sb);
    outputs.publish();
    for (const n of notes) console.log(`fit ${n}`);
    for (const w of warnings) console.warn(`WARN ${w}`);
  },
  speak: async () => {
    const sb = readStoryboard();
    if (sb.moments.some(m => m.say !== undefined && !m.audio)) await prepare();
    await voiceStage(sb);
  },
  say: async () => {
    if (storyboardArg === undefined) die('usage: animatic.mjs say "<one line>" [-o sample.wav]');
    await prepare();
    const wav = path.resolve(String(flags.o ?? "sample.wav"));
    outputs.plan([], [wav]);
    const temp = outputs.stage(wav);
    checkJobParent(path.dirname(temp));
    await synthAll([{ text: storyboardArg, wav: temp, where: "say" }]);
    const seconds = duration(temp);
    outputs.publish();
    const words = wordCount(storyboardArg);
    console.log(`voice: ${voiceLabel()}\n${words} words, ${seconds.toFixed(2)}s (${(words / seconds).toFixed(2)} words/s) -> ${wav}`);
  },
  stitch: async () => {
    const st = await stitch(readStoryboard());
    outputs.publish();
    console.log(`${st.timeline.length} moments, ${st.total.toFixed(1)}s -> ${st.out}`);
  },
};

if (!Object.hasOwn(verbs, verb)) {
  console.log(fs.readFileSync(new URL(import.meta.url)).toString().split("\n").slice(1).join("\n").match(/^(\/\/.*\n)+/)[0].replace(/^\/\/ ?/gm, ""));
  process.exit(verb ? 1 : 0);
}
if (!["estimate", "stitch"].includes(verb)) guardImports(HOME);
await verbs[verb]();
