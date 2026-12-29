import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { test } from "node:test";
import { fileURLToPath } from "node:url";

const script = fileURLToPath(new URL("../../../skills/productivity/animatic/scripts/animatic.mjs", import.meta.url));

test("trap: DYD-2086, the usage was the script's own comment, so deleting comments broke the help | the help names every verb, with a wrong verb and without one", t => {
  const home = fs.mkdtempSync(path.join(fs.realpathSync(os.tmpdir()), "animatic-usage-"));
  t.after(() => fs.rmSync(home, { recursive: true, force: true }));
  for (const [args, status] of [[["--help"], 1], [["no-such-verb"], 1], [[], 0]]) {
    const done = spawnSync(process.execPath, [script, ...args], { cwd: home, encoding: "utf8", env: { ...process.env, ANIMATIC_HOME: home }, timeout: 60000 });
    assert.equal(done.status, status, done.stderr);
    assert.equal(done.stderr, "");
    for (const verb of ["check", "setup", "say", "build", "estimate", "render", "screenshot", "speak", "stitch"])
      assert.match(done.stdout, new RegExp(`^  node animatic\\.mjs ${verb}\\b`, "mu"));
    assert.match(done.stdout, /\$ANIMATIC_HOME/u);
  }
});
