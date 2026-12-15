import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';

test('contract: DYD-3000, npm exposes exactly the structure and test placement commands', () => {
  const manifest = JSON.parse(readFileSync(new URL('../package.json', import.meta.url), 'utf8'));
  assert.deepEqual(manifest.bin, {
    'dydo-check-structure': 'bin/dydo-check-structure.mjs',
    'dydo-check-test-placement': 'bin/dydo-check-test-placement.mjs',
  });
});
