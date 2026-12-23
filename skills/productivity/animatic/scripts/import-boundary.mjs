// Shared by the synchronous hooks and Node's older asynchronous ESM loader.
// The latter runs in another realm, so it cannot use a mutable set of roots
// populated by check. Derive the installation from each importing file.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath, pathToFileURL } from "node:url";

// Both imports pass through the same loader realm, even on older Node.
// Return the checked module's ESM cache key when the frame generator asks
// for the package path. Resolving that alias again could select another file.
const checker = new URL("./dependency-scope.mjs", import.meta.url).href;
const renderer = new URL("./frames.mjs", import.meta.url).href;
const shikiEntries = new Map();

function selectShiki(request) {
  if (!shikiEntries.has(request)) {
    const root = path.dirname(path.dirname(request));
    const entry = fs.realpathSync.native(request);
    if (!entry.startsWith(root + path.sep)) throw Error("Shiki entry outside " + root);
    shikiEntries.set(request, pathToFileURL(entry).href);
  }
  return { url: shikiEntries.get(request), shortCircuit: true };
}

let home = process.env.ANIMATIC_HOME;
export function initialize(directory) {
  home = directory ?? process.env.ANIMATIC_HOME;
}

export function assertLocal(parent, target, name) {
  if (!home || !parent || !path.isAbsolute(target)) return;
  const [first, second] = path.relative(home, parent).split(path.sep);
  const project = /^\.animatic-packages-\d+$/.test(first);
  if ((project ? second : first) !== "node_modules") return;
  const root = path.join(home, project ? first : "", "node_modules");
  const file = fs.realpathSync.native(target);
  if (!file.startsWith(root + path.sep)) throw Error("Dependency outside the selected installation: " + name);
}

export function resolve(name, context, next) {
  if (context.parentURL === checker && name.endsWith("/node_modules/shiki/dist/index.mjs")) {
    return selectShiki(fileURLToPath(name));
  }
  if (context.parentURL === renderer && path.isAbsolute(name)) {
    const url = shikiEntries.get(name);
    if (!url) throw Error("Unchecked Shiki entry");
    return { url, shortCircuit: true };
  }
  function checked(result) {
    if (context.parentURL?.startsWith("file:") && result.url.startsWith("file:")) {
      assertLocal(fileURLToPath(context.parentURL), fileURLToPath(result.url), name);
    }
    return result;
  }
  const result = next(name, context);
  return result.then ? result.then(checked) : checked(result);
}
