import fs from "node:fs";
import path from "node:path";
import { flags, HOME, storyboardArg, ttsKey, verb } from "./toolchain.mjs";
import { Made } from "./made.mjs";
import { discard } from "./media.mjs";
import { checkJobParent } from "./native-speech.mjs";
import { speak, voiceFile } from "./speech.mjs";

function effective(file) {
  const stat = fs.lstatSync(file, { throwIfNoEntry: false });
  if (stat) return fs.realpathSync.native(file);
  const parent = path.dirname(file);
  if (parent === file) throw Error("Unavailable drive or folder: " + file);
  return path.join(effective(parent), path.basename(file));
}

function keys(file) {
  const name = effective(file);
  const stat = fs.statSync(file, { bigint: true, throwIfNoEntry: false });
  const result = [process.platform === "linux" ? name : name.toLowerCase()];
  if (stat?.ino) result.push(stat.dev + ":" + stat.ino);
  return result;
}

function refuse(files) {
  if (!files.length) return;
  throw Error("Files in the way. No earlier build of this storyboard made them, or they changed since:\n"
    + files.map(file => "  " + file + "\n").join("")
    + "None of them was replaced. Move them, or put this animatic elsewhere with --to <folder>. "
    + "For the movie or the sheet alone, use -o or --sheet.");
}

class Outputs {
  constructor() {
    this.reserved = new Map();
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
    moment.localAssets = false;
    page.on("request", request => {
      if (request.url().startsWith("file:")) moment.localAssets = true;
    });
  }

  publish() {
    refuse(this.made?.inTheWay([...this.staged.keys()]) ?? []);
    const settle = this.made?.add(this.staged);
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
    settle?.();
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
  if (!voicing) inputs.push(...voices);
  return voicing ? [...voices] : [];
}

function planOutputs(sb, house) {
  const { build } = sb;
  const rendering = verb === "build" || verb === "render";
  const stitching = verb === "build" || verb === "stitch";
  const voicing = verb === "build" || verb === "speak";
  const inputs = [path.resolve(storyboardArg)];
  const targets = [];
  if (rendering) {
    inputs.push(house);
    if (flags.css) inputs.push(path.resolve(String(flags.css)));
    targets.push(path.join(build, "frames.json"));
    if (verb === "build") flags.sheet ??= path.join(path.dirname(build), "sheet.png");
    if (flags.sheet) targets.push(path.resolve(String(flags.sheet)));
  }
  if (stitching) {
    sb.movie = path.resolve(String(flags.o ?? flags.out ?? path.join(path.dirname(build), "animatic.mp4")));
    targets.push(sb.movie, path.join(build, "timeline.json"));
  }
  const voices = planMoments(sb, { rendering, voicing, stitching }, inputs, targets);
  inputs.push(...["rates.json", "rates"].map(name => path.join(HOME, name)).filter(file => fs.existsSync(file)));
  // The file name alone would make two storyboards sharing a --to folder one.
  outputs.made = new Made(build, effective(path.resolve(storyboardArg)));
  const found = outputs.made.inTheWay(targets);
  if (!found.every(file => fs.lstatSync(file).isFile())) refuse(found);
  outputs.plan(inputs, [...targets, ...voices]);
  refuse(found);
  fs.mkdirSync(path.join(build, "voice"), { recursive: true });
}

async function voiceStage({ build, moments }) {
  const scratch = path.join(outputs.scratch(path.join(build, "voice")), "voice");
  fs.mkdirSync(scratch);
  if (moments.some(m => m.say !== undefined && !m.audio)) checkJobParent(scratch);
  await speak({ build, moments, scratch });
}

export { outputs, planOutputs, voiceStage };
