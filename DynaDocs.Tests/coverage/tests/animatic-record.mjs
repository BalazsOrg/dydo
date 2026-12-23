import { createHash } from "node:crypto";
import fs from "node:fs";
import path from "node:path";

const record = "build/made/earlier.json";

export function earlier(f, ...names) {
  const { files } = fs.existsSync(f.file(record)) ? JSON.parse(f.read(record)) : { files: {} };
  for (const name of names) {
    if (fs.existsSync(f.file(name))) files[path.posix.relative("build", name)] = createHash("sha256").update(fs.readFileSync(f.file(name))).digest("hex");
  }
  f.put(record, JSON.stringify({ storyboard: fs.realpathSync.native(f.file("story.json")), files }));
  return f;
}
