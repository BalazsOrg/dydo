import fs from "node:fs";
import Module from "node:module";
import path from "node:path";
import { pathToFileURL } from "node:url";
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

// Node tests conditions in object order. A later branch cannot rescue a
// selected file that is missing on disk.
function selected(entry, conditions) {
  if (typeof entry === "string" || entry === null) return entry;
  for (const [condition, value] of Object.entries(entry)) {
    if (!Array.isArray(entry) && !conditions.has(condition)) continue;
    const target = selected(value, conditions);
    if (target !== undefined) return target;
  }
}

function checkFile(dir, target, suffixes) {
  const file = path.resolve(dir, target);
  if (!suffixes.some(suffix => fs.statSync(file + suffix, { throwIfNoEntry: false })?.isFile()
      && inside(dir, fs.realpathSync.native(file + suffix)))) {
    throw Error("Missing local package entry: " + file);
  }
}

function checkEntry(dir, pkg, conditions) {
  if (!pkg.exports) {
    if (!pkg.main && (pkg.types || pkg.typings || pkg.bin)) return;
    checkFile(dir, pkg.main || "index", ["", ".js", ".json", ".node", "/index.js", "/index.json", "/index.node"]);
    return;
  }
  const entries = Object.entries(pkg.exports).filter(([key]) => key.startsWith("./") && !key.includes("*"));
  const root = pkg.exports["."] ?? pkg.exports;
  // Wildcards and dynamic language paths are exercised by the renderer probe.
  const paths = root === pkg.exports && entries.length ? entries.map(([, value]) => value) : [root];
  for (const entry of paths) {
    const target = selected(entry, conditions);
    if (target) checkFile(dir, target, [""]);
  }
}

export function checkDependencies(name, home) {
  const root = path.join(home, "node_modules");
  if (!fs.existsSync(path.join(root, name))) return; // Normal missing-package diagnostic.
  const seen = new Set();
  const conditions = new Set(["node", "node-addons", "default", name === "shiki" ? "import" : "require"]);
  if (process.features.require_module) conditions.add("module-sync");
  function visit(dir) {
    if (seen.has(dir)) return;
    seen.add(dir);
    const file = path.join(dir, "package.json");
    const pkg = fs.existsSync(file) ? JSON.parse(fs.readFileSync(file, "utf8")) : {};
    if (dir !== path.join(root, name)) checkEntry(dir, pkg, conditions);
    const required = new Set(Object.keys(pkg.dependencies ?? {}));
    for (const peer of Object.keys(pkg.peerDependencies ?? {})) {
      if (!pkg.peerDependenciesMeta?.[peer]?.optional) required.add(peer);
    }
    for (const optional of Object.keys(pkg.optionalDependencies ?? {})) required.delete(optional);
    for (const dep of required) visit(dependencyDir(root, dir, dep));
  }
  visit(dependencyDir(root, root, name));
}

// Match the pinned frame generator's theme, extension aliases and load path.
const aliases = { yml: "yaml", mjs: "js", cjs: "js", mts: "ts", cts: "ts", md: "markdown", sh: "bash", zsh: "bash", py: "python", rb: "ruby", rs: "rust" };
const theme = "vitesse-dark";
const checked = new Set();

export async function verifyShiki(home, lang = "js", inferred = false) {
  const root = path.join(home, "node_modules", "shiki");
  const entry = fs.realpathSync.native(path.join(root, "dist", "index.mjs"));
  if (!inside(root, entry)) throw Error("Shiki entry outside " + root);
  const key = JSON.stringify([entry, lang]);
  if (checked.has(key)) return home;
  const shiki = await import(pathToFileURL(entry).href);
  // Only an unrecognized extension may fall back. A registered language
  // whose loader fails means this installation is broken.
  if (inferred && shiki.bundledLanguages && !Object.hasOwn(shiki.bundledLanguages, lang)) return;
  const highlighter = await shiki.createHighlighter({ themes: [theme], langs: [] });
  try {
    if (lang !== "text") await highlighter.loadLanguage(lang);
    const { tokens } = highlighter.codeToTokens("x", { lang, theme });
    if (tokens?.[0]?.[0]?.content !== "x") throw Error("Shiki returned no highlighted text");
    checked.add(key);
    return home;
  } finally {
    await highlighter?.dispose?.();
  }
}

export async function codeHome(home, spec, optional, warnings) {
  if (spec.type !== "code") return home;
  const ext = path.extname(spec.path ?? "").slice(1).toLowerCase();
  const lang = spec.lang ?? aliases[ext] ?? (ext || "text");
  try {
    if (optional) {
      if (!fs.existsSync(path.join(home, "node_modules", "shiki"))) return undefined;
      checkDependencies("shiki", home);
      await verifyShiki(home);
    }
    return await verifyShiki(home, lang, spec.lang == null && lang === ext);
  } catch (error) {
    const message = "Shiki cannot highlight " + lang + " with " + theme + ": " + error.message;
    if (!optional) throw Error(message);
    if (warnings) warnings.push(message + ". Rendering escaped plain code.");
    else console.warn("WARN " + message + ". Standalone render can use escaped plain code.");
    return undefined;
  }
}
