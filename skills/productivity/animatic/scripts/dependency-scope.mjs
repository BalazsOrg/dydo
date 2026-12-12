import fs from "node:fs";
import Module from "node:module";
import path from "node:path";
import { spawnSync } from "node:child_process";
import { assertLocal, initialize, resolve } from "./import-boundary.mjs";

const inside = (root, file) => file === root || file.startsWith(root + path.sep);

export function guardImports(home) {
  initialize(home);
  if (Module.registerHooks) {
    Module.registerHooks({ resolve });
    return;
  }

  // Node 18's ESM loader does not see require(). Guard the CommonJS resolution
  // separately, before the loader can execute an ancestor's module.
  const original = Module._resolveFilename;
  Module._resolveFilename = function (name, parent, ...args) {
    const target = original.call(this, name, parent, ...args);
    assertLocal(parent?.filename, target, name);
    return target;
  };
  const loader = new URL("./import-boundary.mjs", import.meta.url).href;
  if (Module.register) {
    Module.register(loader, { data: home });
  } else if (!process.execArgv.includes(loader)) {
    // Before 18.19 a loader can only be supplied at process startup. This runs
    // before dispatch, so the selected command still executes exactly once.
    const args = [...process.execArgv, "--experimental-loader", loader, ...process.argv.slice(1)];
    const child = spawnSync(process.execPath, args, { stdio: "inherit", env: { ...process.env, ANIMATIC_HOME: home } });
    if (child.error) throw child.error;
    process.exit(child.status ?? 1);
  }
}

// Follow nearest node_modules first, stopping at this project's boundary. A
// package may have no public entry point (e.g. data or subpath exports only).
function dependencyDir(root, from, name) {
  if (!/^(?:@[^/\\]+\/)?[^/\\]+$/.test(name) || name.includes("..")) throw Error("Invalid dependency: " + name);
  for (let dir = from; inside(root, dir); dir = path.dirname(dir)) {
    const candidate = path.join(dir === root ? root : path.join(dir, "node_modules"), name);
    if (fs.existsSync(candidate)) {
      const resolved = fs.realpathSync.native(candidate);
      if (inside(root, resolved) && fs.statSync(resolved).isDirectory()) return resolved;
      break;
    }
  }
  throw Error("Missing local dependency: " + name);
}

function targets(entry) {
  if (typeof entry === "string") return [entry];
  if (Array.isArray(entry)) return entry.flatMap(targets);
  if (!entry || typeof entry !== "object") return [];
  return ["node", "import", "require", "default"].flatMap(key => targets(entry[key]));
}

function checkEntry(dir, pkg) {
  // Subpath-only exports and declarations have no required JS root entry.
  const entry = pkg.exports?.["."] ?? pkg.exports;
  if (entry && Object.keys(entry).some(k => k.startsWith("./")) && !pkg.exports["."]) return;
  if (!entry && !pkg.main && (pkg.types || pkg.typings || pkg.bin)) return;
  const candidates = entry ? targets(entry) : [pkg.main || "index"];
  for (const target of candidates) {
    const file = path.resolve(dir, target);
    const suffixes = entry ? [""] : ["", ".js", ".json", ".node", "/index.js", "/index.json", "/index.node"];
    if (suffixes.some(suffix => fs.statSync(file + suffix, { throwIfNoEntry: false })?.isFile()
        && inside(dir, fs.realpathSync.native(file + suffix)))) return;
  }
  throw Error("Missing local package entry: " + dir);
}

export function checkDependencies(name, home) {
  const root = path.join(home, "node_modules");
  if (!fs.existsSync(path.join(root, name))) return; // Normal missing-package diagnostic.
  const seen = new Set();
  function visit(dir) {
    if (seen.has(dir)) return;
    seen.add(dir);
    const file = path.join(dir, "package.json");
    const pkg = fs.existsSync(file) ? JSON.parse(fs.readFileSync(file, "utf8")) : {};
    if (dir !== path.join(root, name)) checkEntry(dir, pkg);
    const required = new Set(Object.keys(pkg.dependencies ?? {}));
    for (const peer of Object.keys(pkg.peerDependencies ?? {})) {
      if (!pkg.peerDependenciesMeta?.[peer]?.optional) required.add(peer);
    }
    for (const optional of Object.keys(pkg.optionalDependencies ?? {})) required.delete(optional);
    for (const dep of required) visit(dependencyDir(root, dir, dep));
  }
  visit(dependencyDir(root, root, name));
}

export function optionalShiki(home) {
  try {
    checkDependencies("shiki", home);
    return home;
  } catch {
    // The standalone renderer already supports escaped plain code.
    return undefined;
  }
}
