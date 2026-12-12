import fs from "node:fs";
import Module from "node:module";
import path from "node:path";
import { fileURLToPath } from "node:url";

const roots = new Set();
const inside = (root, file) => file === root || file.startsWith(root + path.sep);

// Npm's required graph covers lazy imports too. On Node versions with synchronous
// hooks, enforce the boundary on the actual CJS and ESM loads as well, including
// imports omitted from a manifest. Leave builtins and other CLI imports alone.
Module.registerHooks?.({
  resolve(specifier, context, next) {
    const result = next(specifier, context);
    if (!context.parentURL?.startsWith("file:") || !result.url.startsWith("file:")) return result;
    const parent = fileURLToPath(context.parentURL);
    for (const root of roots) {
      if (inside(root, parent) && !inside(root, fs.realpathSync.native(fileURLToPath(result.url)))) {
        throw Error("Dependency outside the selected installation: " + specifier);
      }
    }
    return result;
  },
});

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

export function checkDependencies(name, home) {
  const root = path.join(home, "node_modules");
  if (!fs.existsSync(path.join(root, name))) return; // Normal missing-package diagnostic.
  roots.add(root);
  const seen = new Set();
  function visit(dir) {
    if (seen.has(dir)) return;
    seen.add(dir);
    const file = path.join(dir, "package.json");
    if (!fs.existsSync(file)) return; // Node also accepts a bare index.js.
    const pkg = JSON.parse(fs.readFileSync(file, "utf8"));
    const required = new Set(Object.keys(pkg.dependencies ?? {}));
    for (const peer of Object.keys(pkg.peerDependencies ?? {})) {
      if (!pkg.peerDependenciesMeta?.[peer]?.optional) required.add(peer);
    }
    for (const optional of Object.keys(pkg.optionalDependencies ?? {})) required.delete(optional);
    for (const dep of required) visit(dependencyDir(root, dir, dep));
  }
  visit(dependencyDir(root, root, name));
}
