import { createRequire } from "node:module";
import fs from "node:fs";
import { checkDependencies, verifyShiki } from "./dependency-scope.mjs";
import path from "node:path";

// Each npm step owns a new project. A completed step supersedes only the
// packages it supplied. Existing homes without these directories still work.
export function packageProjects(home) {
  const roots = new Map();
  let next = 1;
  if (fs.existsSync(home)) {
    for (const entry of fs.readdirSync(home, { withFileTypes: true })) {
      const match = /^\.animatic-packages-([1-9]\d*)$/.exec(entry.name);
      if (!match) continue;
      const number = Number(match[1]);
      next = Math.max(next, number + 1);
      const dir = path.join(home, entry.name);
      const marker = path.join(dir, ".complete");
      if (!entry.isDirectory() || !fs.lstatSync(marker, { throwIfNoEntry: false })?.isFile()) continue;
      for (const name of fs.readFileSync(marker, "utf8").split("\n")) {
        if ((roots.get(name)?.number ?? 0) < number) roots.set(name, { number, dir });
      }
    }
  }
  return { roots, destination: path.join(home, ".animatic-packages-" + next) };
}

export function isFile(file, mode = fs.constants.R_OK, minBytes = 1) {
  try {
    fs.accessSync(file, mode);
    const stat = fs.statSync(file);
    return stat.isFile() && stat.size >= minBytes;
  } catch {
    return false;
  }
}

// Node may resolve a missing dependency from a parent installation. Validate
// the real path against the project being checked, including during setup.
function contained(root, file) {
  const resolved = fs.realpathSync.native(file);
  if (!resolved.startsWith(root + path.sep)) throw Error(`package outside ${root}`);
  return resolved;
}

export function local(name, home) {
  const entry = createRequire(path.join(home, "package.json")).resolve(name);
  return contained(path.join(home, "node_modules", name), entry);
}

function checkPlaywright(entry, modules) {
  const load = createRequire(entry);
  contained(modules, load.resolve("playwright-core/package.json"));
  const cli = contained(path.join(modules, "playwright"), path.join(modules, "playwright", "cli.js"));
  const { chromium } = load(entry);
  return isFile(cli) && typeof chromium.launch === "function" && !!chromium.executablePath();
}

function checkKokoro(entry, modules, voice) {
  const load = createRequire(entry);
  const transformers = contained(modules, load.resolve("@huggingface/transformers"));
  if (!load(transformers).env || typeof load(entry).KokoroTTS?.from_pretrained !== "function") return "kokoro-js";
  return voiceProblem(entry, modules, voice);
}

// Kokoro-82M selects a 256-float style vector by token count (0..509).
// Inspect the whole local table without speaking or loading remote resources.
export function voiceProblem(entry, modules, voice) {
  const root = path.join(modules, "kokoro-js");
  const file = path.resolve(path.dirname(entry), "../voices", voice + ".bin");
  const problem = `kokoro-js voice "${voice}" (check the name or restore the package)`;
  try {
    const row = 256 * 4;
    if (!isFile(file, fs.constants.R_OK, 510 * row)) return problem;
    const data = fs.readFileSync(contained(root, file));
    if (data.length < 510 * row || data.length % row) return problem;
    for (let start = 0; start < 510 * row; start += row) {
      let nonzero = false;
      for (let i = start; i < start + row; i += 4) {
        const value = data.readFloatLE(i);
        if (!Number.isFinite(value)) return problem;
        if (value !== 0) nonzero = true;
      }
      if (!nonzero) return problem;
    }
  } catch {
    return problem;
  }
}

// Verify the same entry points before activating a project and before use.
// Checking packages never launches Chromium or loads model weights.
export async function packageProblem(name, home, voice) {
  try {
    checkDependencies(name, home);
  } catch (error) {
    return error.message;
  }
  try {
    const entry = local(name, home);
    const modules = path.join(home, "node_modules");
    if (name === "playwright" && !checkPlaywright(entry, modules)) return name;
    if (name === "kokoro-js") return checkKokoro(entry, modules, voice);
    if (name === "shiki") await verifyShiki(home);
  } catch {
    return name;
  }
}
