import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const command = fileURLToPath(new URL('../eslint-plugin-dydo/bin/dydo-check-structure.mjs', import.meta.url));

function run(args, input, exit, entry = command) {
  const result = spawnSync(process.execPath, [entry, ...args], {
    cwd: new URL('./', import.meta.url), input, encoding: 'utf8', timeout: 15000,
    env: {
      PATH: process.env.PATH, SystemRoot: process.env.SystemRoot,
      GIT_CONFIG_NOSYSTEM: '1', GIT_CONFIG_GLOBAL: process.platform === 'win32' ? 'NUL' : '/dev/null',
      GIT_OPTIONAL_LOCKS: '0',
    },
  });
  assert.ifError(result.error);
  assert.equal(result.status, exit, `${args.join(' ')}\n${result.stderr}`);
  return result.stderr.trim().split(/\r?\n/).filter(Boolean);
}

function inventory(stack, files, exit) {
  return run([stack, '-'], files.join('\0') + '\0', exit);
}

// Job: contract: dotnet.md and typescript.md dydo-check-structure, count only direct source files with a limit of 15
for (const [stack, suffix, extra, ignored] of [
  ['backend', 'cs', ['End.cs'], ['README.md', 'test.ts', 'bin/Utils/x.cs', 'obj/Utils/y.cs', 'Migrations/Utils/z.cs']],
  ['frontend', 'ts', ['index.ts', 'a.tsx', 'b.mts', 'c.mjs', 'd.css'],
    ['README.md', 'Cart.cs', 'a.test.tsx', 'b.spec.mts', '__tests__/utils/x.ts', '__mocks__/utils/y.ts']],
]) {
  test(`${stack} accepts 15 and reports the 16th direct source`, () => {
    const files = Array.from({ length: 15 }, (_, i) => `cart/${i}.${suffix}`);
    const atLimit = [...files.slice(extra.length), ...extra.map(path => 'cart/' + path),
      ...ignored.map(path => 'cart/' + path), `cart/items/one.${suffix}`];
    assert.deepEqual(inventory(stack, atLimit, 0), []);
    const errors = inventory(stack, [...atLimit, `cart/another.${suffix}`], 1);
    assert.equal(errors.length, 1);
    assert.match(errors[0], /^cart: folder-size: 16 .*15/);
  });
}

// Job: contract: dotnet.md and typescript.md catch-all lists, whole ancestor names ignore case
for (const [stack, names] of [
  ['backend', 'Services Helpers Utils Common Misc Interfaces Utilities Extensions Exceptions Shared'],
  ['frontend', 'services helpers utils common misc util components hooks types primitives sections constants shared'],
]) {
  test(`${stack} reports every catch-all ancestor and permits more specific names`, () => {
    const banned = names.split(' ').map(name => 'cart/' + name.toUpperCase());
    const files = banned.flatMap(path => [path + '/items/input.cs', path + '/items/price.ts', path + 'ForCart/read.ts']);
    files.push('cart/SERVICES/MISC/icons/play.svg');
    banned.push('cart/SERVICES/MISC');
    const errors = inventory(stack, files, 1);
    assert.deepEqual(errors.map(line => line.split(': catch-all:')[0]).sort(), banned.sort());
  });
}

// Job: contract: typescript.md, root generated is exempt and nested generated is checked
test('only the source root owns a generated output tree', () => {
  assert.deepEqual(inventory('frontend', ['generated/services/a.ts', 'shared/items/a.ts'], 0), []);
  const errors = inventory('frontend', ['cart/generated/utils/a.ts'], 1);
  assert.match(errors[0], /^cart\/generated\/utils: catch-all:/);
});

// Job: trap: DYD-2980 and DYD-2990, selecting a Git subtree lost its depth relative to the source root
test('Git paths are relative to the selected root, or to the checkout by default', () => {
  const root = 'fixtures/frontend';
  const nested = root + '/features/player/shared';
  const atRoot = root + '/shared';
  assert.deepEqual(run(['frontend', atRoot, '--source-root', root], '', 0), []);
  assert.match(run(['frontend', atRoot, '--source-root', root + '/features'], '', 2).join('\n'), /inside the source root/);
  for (const directory of [root, nested]) {
    const errors = run(['frontend', directory, '--source-root', root], '', 1);
    assert.equal(errors.length, 1);
    assert.ok(errors[0].startsWith(nested + ': catch-all:'), errors[0]);
  }
  for (const stack of ['backend', 'frontend']) {
    const errors = run([stack, atRoot], '', 1);
    assert.match(errors[0], /^lint\/structure\/fixtures\/frontend\/shared: catch-all:/);
  }
});

// Job: trap: DYD-3006, installed users were directed to an absent checkout script
for (const [entry, usage] of [
  [command, 'dydo-check-structure'],
  [fileURLToPath(new URL('./check-structure.mjs', import.meta.url)), 'node lint/structure/check-structure.mjs'],
]) {
  test(`usage points back to ${usage}`, () => {
    const [line, hint] = run([], '', 2, entry);
    assert.equal(line, `Usage: ${usage} <backend|frontend> <directory> [--source-root <directory>]`);
    assert.match(hint, /Git worktree.*git ls-files -z/);
  });
}

// Job: trap: DYD-2982, nested generated folders hid crowded handwritten code
test('nested generated folders still have a size limit', () => {
  const output = Array.from({ length: 16 }, (_, i) => `generated/part${i}.ts`);
  assert.deepEqual(inventory('frontend', output, 0), []);
  const errors = inventory('frontend', output.map(path => 'features/player/' + path), 1);
  assert.match(errors[0], /^features\/player\/generated: folder-size: 16 /);
});

// Job: trap: DYD-2983, empty records slipped through beside valid paths
for (const input of ['\0\0', '\0a.ts\0', 'a.ts\0\0b.ts\0', 'a.ts\0\0']) {
  test(`reject an empty record in ${JSON.stringify(input)}`, () => {
    assert.match(run(['frontend', '-'], input, 2).join('\n'), /inventory/);
  });
}

// Job: contract: stack records dydo-check-structure, invalid usage and malformed inventories exit 2
for (const [args, input] of [
  [['unknown', '-'], 'x\0'], [['backend', '-'], ''], [['frontend', '-'], 'cart.ts'],
  [['backend', '-'], '\0'], [['frontend', '.', '--source-root', 'fixtures'], ''],
]) {
  test(`reject ${JSON.stringify(args)} with ${JSON.stringify(input)}`, () => {
    assert.ok(run(args, input, 2).length > 0, 'expected a usage or input diagnostic');
  });
}
