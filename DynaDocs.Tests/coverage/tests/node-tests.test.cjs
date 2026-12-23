const assert = require('node:assert/strict');
const path = require('node:path');
const { spawnSync } = require('node:child_process');
const { test } = require('node:test');
const { maintainedTests } = require('../node_tests.cjs');

const repoRoot = path.resolve(__dirname, '..', '..', '..');

// Job: trap: DYD-3284, the test-placement and structure tests sat outside every folder the runner
// searched, so no gate ran them.
test('the runner finds every tracked Node test file in the repository', () => {
  const listed = spawnSync('git', ['ls-files', '-z', '--', '*.test.js', '*.test.cjs', '*.test.mjs'], {
    cwd: repoRoot, encoding: 'utf8',
  });
  assert.equal(listed.status, 0, listed.stderr);
  const tracked = listed.stdout.split('\0').filter(Boolean).map((file) => path.resolve(repoRoot, file));
  assert.ok(tracked.length, 'git ls-files found no Node test files');

  const found = new Set(maintainedTests(repoRoot));

  assert.deepEqual(tracked.filter((file) => !found.has(file)), []);
});
