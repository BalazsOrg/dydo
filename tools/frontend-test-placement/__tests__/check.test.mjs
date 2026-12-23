import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const check = fileURLToPath(new URL('../check.mjs', import.meta.url));

function run(fixture) {
  const result = spawnSync(process.execPath, [check, fixture], {
    cwd: new URL('./fixtures/', import.meta.url),
    encoding: 'utf8',
  });
  if (result.error) throw result.error;
  return result;
}

test('contract: DYD-1611, LC-1976 G3 reports both test and spec files outside __tests__', () => {
  const { status, stderr } = run('misplaced');
  assert.equal(status, 1, stderr);
  for (const path of [join('cart', 'total.test.ts'), join('cart', '__tests__old', 'apply.coupon.spec.tsx')]) {
    assert.ok(stderr.includes(path), `Expected a finding for ${path}, got:\n${stderr}`);
  }
  assert.match(stderr, /__tests__\//);
});

test('contract: DYD-1611, LC-1976 G3 accepts named and behaviour tests in the concept’s __tests__', () => {
  const { status, stderr } = run('placed');
  assert.equal(status, 0, stderr);
  assert.equal(stderr, '');
});
