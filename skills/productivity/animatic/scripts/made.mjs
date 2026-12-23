import { createHash, randomUUID } from "node:crypto";
import fs from "node:fs";
import path from "node:path";
import { discard } from "./media.mjs";

const digest = file => createHash("sha256").update(fs.readFileSync(file)).digest("hex");

export class Made {
  constructor(build, storyboard) {
    this.build = build;
    this.dir = path.join(build, "made");
    this.storyboard = path.basename(storyboard);
  }

  records() {
    try {
      return fs.readdirSync(this.dir).flatMap(name => this.read(path.join(this.dir, name)));
    } catch {
      return [];
    }
  }

  read(record) {
    try {
      const { storyboard, files } = JSON.parse(fs.readFileSync(record, "utf8"));
      return storyboard === this.storyboard ? [{ record, files: new Map(Object.entries(files)) }] : [];
    } catch {
      return [];
    }
  }

  inTheWay(files) {
    const records = this.records();
    return files.filter(file => fs.lstatSync(file, { throwIfNoEntry: false }) && !this.recorded(file, records));
  }

  recorded(file, records) {
    if (!fs.lstatSync(file, { throwIfNoEntry: false })?.isFile()) return undefined;
    const hash = digest(file);
    return records.some(({ files }) => files.get(this.key(file)) === hash) ? hash : undefined;
  }

  key(file) {
    return path.relative(this.build, file).split(path.sep).join("/");
  }

  add(staged) {
    const earlier = this.records();
    const files = new Map([...staged].map(([file, temp]) => [this.key(file), digest(temp)]));
    for (const key of earlier.flatMap(({ files }) => [...files.keys()])) {
      const hash = files.has(key) ? undefined : this.recorded(path.resolve(this.build, key), earlier);
      if (hash) files.set(key, hash);
    }
    fs.mkdirSync(this.dir, { recursive: true });
    const text = JSON.stringify({ storyboard: this.storyboard, files: Object.fromEntries(files) }, null, 2);
    fs.writeFileSync(path.join(this.dir, randomUUID() + ".json"), text, { flag: "wx" });
    return () => earlier.forEach(({ record }) => discard(record));
  }
}
