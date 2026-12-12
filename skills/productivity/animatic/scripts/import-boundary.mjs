// Shared by the synchronous hooks and Node's older asynchronous ESM loader.
// The latter runs in another realm, so it cannot use a mutable set of roots
// populated by check. Derive the installation from each importing file.
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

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
  function checked(result) {
    if (context.parentURL?.startsWith("file:") && result.url.startsWith("file:")) {
      assertLocal(fileURLToPath(context.parentURL), fileURLToPath(result.url), name);
    }
    return result;
  }
  const result = next(name, context);
  return result.then ? result.then(checked) : checked(result);
}
