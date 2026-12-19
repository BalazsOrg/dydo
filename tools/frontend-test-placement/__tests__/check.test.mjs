import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, realpathSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, parse } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const checkout = fileURLToPath(new URL('../check.mjs', import.meta.url));
const bin = fileURLToPath(new URL('../../../lint/eslint-plugin-dydo/bin/dydo-check-test-placement.mjs', import.meta.url));

function scan(command, args, exit) {
  const result = spawnSync(process.execPath, [command, ...args], {
    cwd: new URL('./fixtures/', import.meta.url), encoding: 'utf8', timeout: 15000,
    env: { PATH: process.env.PATH, SystemRoot: process.env.SystemRoot },
  });
  assert.ifError(result.error);
  assert.equal(result.status, exit, result.stderr);
  assert.equal(result.stdout, '');
  return result.stderr;
}

// Job: contract: typescript.md frontend-test-placement, scan recursively and skip only exact __tests__ directories
for (const [name, command] of [['checkout', checkout], ['package', bin]]) {
  test(`${name} accepts concept tests silently and names every misplaced test and spec`, () => {
    assert.equal(scan(command, ['placed'], 0), '');
    const errors = scan(command, ['misplaced'], 1).trim().split(/\r?\n/);
    assert.equal(errors.length, 2);
    for (const line of errors) assert.match(line, /__tests__\//);
    for (const path of ['total.test.ts', join('__tests__old', 'apply.coupon.spec.tsx')])
      assert.ok(errors.some(line => line.includes(join('misplaced', 'cart', path))), errors.join('\n'));
  });
}

// Job: contract: typescript.md frontend-test-placement, wrong arity and filesystem errors have distinct exits
for (const [name, command] of [['checkout', checkout], ['package', bin]]) {
  test(`${name} distinguishes usage from a missing scan root`, () => {
    for (const args of [[], ['placed', 'misplaced']]) assert.match(scan(command, args, 2), /Usage:/);
    assert.match(scan(command, ['absent'], 1), /absent/);
  });
}

// Job: contract: typescript.md frontend-test-placement, skip symlink entries and include tests runners miss
test('a linked directory is outside the scan and an unfamiliar extension still counts', (t) => {
  const temp = realpathSync(tmpdir());
  assert.notEqual(temp, parse(temp).root);
  const root = mkdtempSync(join(temp, 'dydo-placement-'));
  t.after(() => rmSync(root, { recursive: true, force: true }));
  const source = join(root, 'cart');
  mkdirSync(source);
  const outside = join(root, 'other');
  mkdirSync(outside);
  writeFileSync(join(outside, 'outside.test.ts'), '');
  symlinkSync(outside, join(source, 'linked'), process.platform === 'win32' ? 'junction' : 'dir');
  assert.equal(scan(bin, [source], 0), '');
  writeFileSync(join(source, 'checkout.spec.custom'), '');
  assert.match(scan(bin, [source], 1), /checkout\.spec\.custom/);
});
