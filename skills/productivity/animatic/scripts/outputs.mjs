import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { flags, HOME, storyboardArg, ttsKey, verb } from "./toolchain.mjs";
import { discard } from "./media.mjs";
import { checkJobParent } from "./native-speech.mjs";
import { speak, voiceFile } from "./speech.mjs";

function effective(file) {
  const stat = fs.lstatSync(file, { throwIfNoEntry: false });
  if (stat) return fs.realpathSync.native(file);
  return path.join(effective(path.dirname(file)), path.basename(file));
}

function keys(file) {
  const name = effective(file);
  const stat = fs.statSync(file, { bigint: true, throwIfNoEntry: false });
  const result = [process.platform === "linux" ? name : name.toLowerCase()];
  if (stat?.ino) result.push(stat.dev + ":" + stat.ino);
  return result;
}

function loadedFiles(url, shares) {
  const [, host, address] = url.match(/^file:\/\/([^/?#]*)([^?#]*)/) ?? [];
  if (!address) return [];
  const literal = address.replace(/%(?![0-9a-f]{2})|%(?=2f|5c)/gi, "%25");
  return (shares ? ["", host] : [""]).flatMap(server => {
    try {
      const file = fileURLToPath("file://" + server + literal);
      return fs.statSync(file).isFile() ? [file] : [];
    } catch {
      return [];
    }
  });
}

class Outputs {
  constructor() {
    this.reserved = new Map();
    this.loaded = new Set();
    this.staged = new Map();
    this.directories = new Map();
    this.created = [];
    this.published = [];
    this.retain = new Set();
  }

  plan(inputs, targets) {
    const used = new Map();
    for (const file of inputs.filter(Boolean)) {
      for (const key of keys(file)) used.set(key, file);
    }
    for (const file of targets) {
      const identity = keys(file);
      for (const key of identity) {
        if (used.has(key)) throw Error("Output collision: " + file + " conflicts with " + used.get(key));
        used.set(key, file);
      }
      const stat = fs.lstatSync(file, { throwIfNoEntry: false });
      if (stat && !stat.isFile()) throw Error("Expected a regular output file at " + file);
      if (!this.reserved.has(file)) this.reserved.set(file, identity);
    }
    for (const [file, [name]] of this.reserved) {
      for (let dir = path.dirname(name); dir !== path.dirname(dir); dir = path.dirname(dir)) {
        if (used.has(dir)) throw Error("Output collision: " + file + " needs a directory at " + dir);
      }
    }
  }

  scratch(dir) {
    if (!this.directories.size) {
      for (const [signal, code] of [["SIGHUP", 129], ["SIGINT", 130], ["SIGTERM", 143]]) {
        process.once(signal, () => process.exit(code));
      }
    }
    if (!this.directories.has(dir)) {
      const missing = [];
      for (let at = dir; !fs.existsSync(at); at = path.dirname(at)) missing.push(at);
      fs.mkdirSync(dir, { recursive: true });
      this.created.push(...missing);
      this.directories.set(dir, fs.mkdtempSync(path.join(dir, ".animatic-")));
    }
    return this.directories.get(dir);
  }

  stage(file) {
    if (!this.reserved.has(file)) throw Error("Unplanned output: " + file);
    const dir = path.join(this.scratch(path.dirname(file)), "new");
    fs.mkdirSync(dir, { recursive: true });
    const temp = path.join(dir, path.basename(file));
    this.staged.set(file, temp);
    return temp;
  }

  unchanged(file) {
    return JSON.stringify(keys(file)) === JSON.stringify(this.reserved.get(file));
  }

  afterPublish(work) {
    this.published.push(work);
  }

  replace(file, temp) {
    if (!this.unchanged(file)) throw Error("Output changed: " + file);
    if (!fs.lstatSync(temp).isFile()) throw Error("Missing staged output: " + temp);
    const dir = this.scratch(path.dirname(file));
    const backup = fs.existsSync(file) ? path.join(dir, "previous", path.basename(file)) : null;
    if (backup) {
      fs.mkdirSync(path.dirname(backup), { recursive: true });
      // Keep the live name in place until the replacement rename succeeds.
      // An unwritable destination might also reject a rollback rename.
      try {
        fs.linkSync(file, backup);
      } catch {
        fs.copyFileSync(file, backup, fs.constants.COPYFILE_EXCL);
      }
    }
    fs.renameSync(temp, file);
    return { file, backup, dir };
  }

  watch(page, moment) {
    if (moment) moment.localAssets = false;
    page.on("request", request => {
      const url = request.url();
      if (!url.startsWith("file:")) return;
      if (moment) moment.localAssets = true;
      this.loaded.add(url);
    });
  }

  publish() {
    // Navigation discovers resources that are absent from the storyboard.
    // Reconcile those paths (including links) before replacing any outputs.
    const targets = [...this.reserved.keys()];
    const shares = targets.some(file => file.startsWith("\\\\"));
    const loaded = [...this.loaded].flatMap(url => loadedFiles(url, shares));
    if (loaded.length) this.plan(loaded, targets);
    const changes = [];
    try {
      for (const [file, temp] of this.staged) changes.push(this.replace(file, temp));
    } catch (error) {
      const failures = [error];
      for (const { file, backup, dir } of changes.reverse()) {
        try {
          if (backup) fs.renameSync(backup, file);
          else fs.unlinkSync(file);
        } catch (rollback) {
          this.retain.add(dir);
          failures.push(rollback);
        }
      }
      if (this.retain.size) throw new AggregateError(failures, "Rollback incomplete. Inspect " + [...this.retain].join(", "));
      throw error;
    }
    for (const work of this.published) work();
  }

  cleanup() {
    for (const dir of this.directories.values()) {
      if (!this.retain.has(dir)) discard(dir);
    }
    for (const dir of this.created.sort((a, b) => b.length - a.length)) {
      try {
        fs.rmdirSync(dir);
      } catch {}
    }
  }
}

// One command per CLI process. The exit handler also covers stages that call die().
const outputs = new Outputs();
process.once("exit", () => outputs.cleanup());

function planMoments({ dir, build, moments }, { rendering, voicing, stitching }, inputs, targets) {
  const voices = new Set();
  for (const m of moments) {
    inputs.push(m.image, m.audio, m.html);
    for (const src of [m.spec?.src, m.spec?.diff]) if (typeof src === "string") inputs.push(path.resolve(dir, src));
    if (rendering) targets.push(m.png);
    else if (stitching) inputs.push(m.png);
    if ((voicing || stitching) && m.say !== undefined && !m.audio) voices.add(voiceFile(build, m, ttsKey()));
  }
  if (voicing) targets.push(...voices);
  else inputs.push(...voices);
}

function planOutputs(sb, house) {
  const { dir, build } = sb;
  const rendering = verb === "build" || verb === "render";
  const stitching = verb === "build" || verb === "stitch";
  const voicing = verb === "build" || verb === "speak";
  const inputs = [path.resolve(storyboardArg)];
  const targets = [];
  if (rendering) {
    inputs.push(house);
    if (flags.css) inputs.push(path.resolve(String(flags.css)));
    targets.push(path.join(build, "frames.json"));
    if (verb === "build") flags.sheet ??= path.join(dir, "sheet.png");
    if (flags.sheet) targets.push(path.resolve(String(flags.sheet)));
  }
  if (stitching) {
    sb.movie = path.resolve(String(flags.o ?? flags.out ?? path.join(dir, "animatic.mp4")));
    targets.push(sb.movie, path.join(build, "timeline.json"));
  }
  planMoments(sb, { rendering, voicing, stitching }, inputs, targets);
  inputs.push(...["rates.json", "rates"].map(name => path.join(HOME, name)).filter(file => fs.existsSync(file)));
  outputs.plan(inputs, targets);
  fs.mkdirSync(path.join(build, "voice"), { recursive: true });
}

async function voiceStage({ build, moments }) {
  const scratch = path.join(outputs.scratch(path.join(build, "voice")), "voice");
  fs.mkdirSync(scratch);
  if (moments.some(m => m.say !== undefined && !m.audio)) checkJobParent(scratch);
  await speak({ build, moments, scratch });
}

export { outputs, planOutputs, voiceStage };
