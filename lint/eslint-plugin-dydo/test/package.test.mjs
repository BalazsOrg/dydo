import assert from 'node:assert/strict';
import { readFileSync, statSync } from 'node:fs';
import { test } from 'node:test';

test('contract: DYD-3000, npm exposes exactly the structure and test placement commands', () => {
  const packageRoot = new URL('../', import.meta.url);
  const manifest = JSON.parse(readFileSync(new URL('package.json', packageRoot), 'utf8'));
  assert.deepEqual(manifest.bin, {
    'dydo-check-structure': 'bin/dydo-check-structure.mjs',
    'dydo-check-test-placement': 'bin/dydo-check-test-placement.mjs',
  });
  for (const path of Object.values(manifest.bin)) {
    const target = statSync(new URL(path, packageRoot), { throwIfNoEntry: false });
    assert.ok(target?.isFile(), `Expected a file at ${path}`);
  }
});
