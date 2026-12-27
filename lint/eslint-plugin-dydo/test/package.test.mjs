import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, realpathSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, parse } from 'node:path';
import { test } from 'node:test';

// Job: contract: DYD-3000, npm ships both checker commands with the plugin and leaves test inputs out
test('npm includes both executable targets and excludes fixtures and Steiger configuration', (t) => {
  const tmp = realpathSync(tmpdir());
  assert.notEqual(tmp, parse(tmp).root);
  const home = mkdtempSync(join(tmp, 'dydo-pack-'));
  t.after(() => rmSync(home, { recursive: true, force: true }));
  const args = ['pack', '--dry-run', '--offline', '--json', '--ignore-scripts'];
  const windows = process.platform === 'win32';
  if (windows) args.unshift(join(dirname(process.execPath), 'node_modules/npm/bin/npm-cli.js'));
  const result = spawnSync(windows ? process.execPath : 'npm', args, {
    cwd: new URL('../', import.meta.url), encoding: 'utf8', timeout: 30000,
    env: {
      PATH: process.env.PATH, SystemRoot: process.env.SystemRoot, HOME: home, USERPROFILE: home,
      TMPDIR: home, TEMP: home, TMP: home, npm_config_cache: home, npm_config_update_notifier: 'false',
    },
  });
  assert.ifError(result.error);
  assert.equal(result.status, 0, result.stderr);
  const [pack] = JSON.parse(result.stdout);
  assert.equal(pack.name, 'eslint-plugin-dydo');
  const { bin } = JSON.parse(readFileSync(new URL('../package.json', import.meta.url), 'utf8'));
  assert.deepEqual(bin, {
    'dydo-check-structure': 'bin/dydo-check-structure.mjs',
    'dydo-check-test-placement': 'bin/dydo-check-test-placement.mjs',
  });
  const files = pack.files.map(file => file.path);
  assert.deepEqual(files.filter(path => path.startsWith('bin/')).sort(), Object.values(bin).sort());
  for (const entry of ['index.mjs', 'index.d.mts']) assert.ok(files.includes(entry), `missing ${entry}`);
  assert.deepEqual(files.filter(path => /(^|\/)(?:test|__tests__|fixtures|steiger\.config)/.test(path)), []);
});
