import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { test } from 'node:test';
import { createPlugin } from '../plugin.mjs';
import stepdown from '../rules/stepdown.mjs';

const require = createRequire(
  new URL('../../../DynaDocs.Tests/coverage/package.json', import.meta.url),
);
const { Linter } = require('eslint');
const parser = require('@typescript-eslint/parser');
const linter = new Linter();
const config = {
  ...createPlugin({ name: 'order' }, { stepdown }).configs.recommended,
  languageOptions: { parser },
};

function check(source, expected) {
  const diagnostics = linter.verify(source, config);
  assert.ok(diagnostics.length && diagnostics.every(d => d.ruleId === 'dydo/stepdown' && d.severity === 2),
    JSON.stringify(diagnostics));
  const result = linter.verifyAndFix(source, config);
  assert.equal(result.output, expected, JSON.stringify(result.messages));
  assert.deepEqual(result.messages, []);
  const { range, text } = diagnostics.find(d => d.fix).fix;
  assert.equal(source.slice(0, range[0]) + text + source.slice(range[1]), expected);
  assert.equal(linter.verifyAndFix(result.output, config).fixed, false);
  return result.output;
}

async function evaluate(source) {
  const url = 'data:text/javascript,' + encodeURIComponent(source);
  const module = await import(url);
  return [module.entry(4), module.log];
}

test('contract: DYD-1612, callers precede shared helpers, ties keep first use and source order', async () => {
  const header = "export const log = [];";
  const shared = 'function shared(n) { log.push(n); return n * 2 }';
  const left = 'function left(n) { return shared(n + 1) }';
  const right = 'function right(n) { return shared(n) }';
  const entry = 'export function entry(n) { return [right, left].map(f => f(n)) }';
  const other = 'export function other() { return left(2) }';
  const effect = 'log.push(entry(0))';
  const before = [header, shared, effect, left, entry, right, other].join('\n');
  const after = [header, entry, effect, other, right, left, shared].join('\n');
  assert.deepEqual(await evaluate(check(before, after)), await evaluate(before));
});

test('trap: aliases, recursive callbacks and ASI can change module evaluation', async () => {
  const odd = 'const odd = n => !!n && even(n - 1)';
  const even = 'const even = n => !n || odd(n - 1)';
  const entry = 'function run(n) { return even(n) }';
  const header = "'use client'\nexport const log = [];";
  const footer = '[0, 1].forEach(n => log.push(run(n)))\nexport { run as entry }';
  const before = [header, odd, even, entry, footer].join('\n');
  const after = [header, entry, even, odd + ';', footer].join('\n');
  assert.deepEqual(await evaluate(check(before, after)), await evaluate(before));
});

test('trap: moving only an overload implementation strands its signatures and documentation', () => {
  const helper = '/** Identity. */\nfunction pick(n: number): number;\nfunction pick(n: unknown) { return n }';
  const middle = 'type Value = typeof pick;';
  const entry = 'export default function read() { return pick(3) }';
  check([helper, middle, entry].join('\n'), [entry, middle, helper].join('\n'));
});

test('trap: a shadow or type-only reference must not pull a function ahead of its caller', () => {
  const source = [
    'export function run(leaf: typeof leafType) { return leaf() }',
    'function other() { return leaf() + leafType() }',
    'function leaf() { return 1 }',
    'function leafType() { return 2 }',
  ].join('\n');
  assert.deepEqual(linter.verify(source, config), []);
});

test('trap: returning a function does not make the provider its caller', () => {
  const entry = 'export function entry() { return 1 }';
  for (const provider of [
    'function getEntry() { return entry }',
    'const getEntry = () => entry',
    'function getEntry() { return entry as () => number }',
  ]) {
    const source = entry + '\n' + provider;
    assert.deepEqual(linter.verify(source, config), [], source);
  }
});

test('contract: DYD-2976, calls and callback arguments still put the caller first', () => {
  const entry = 'export function entry() { return 1 }';
  for (const caller of ['function run() { return entry() }', 'const run = () => [0].map(entry)']) {
    check(entry + '\n' + caller, caller + '\n' + entry);
  }
});

test('trap: preserve live bindings, reassignment and default exports', async () => {
  const leaf = 'let leaf = function (n) { return n * 2 }';
  const entry = 'export default n => leaf(n)';
  const update = 'leaf = n => n + 3';
  const before = [leaf, entry, update].join('\n');
  const output = check(before, [entry, leaf, update].join('\n'));
  const run = async text => (await import('data:text/javascript,' + encodeURIComponent(text))).default(4);
  assert.equal(await run(output), await run(before));
});

test('trap: moving lexical declarations can expose a temporal dead zone or change a caught error', () => {
  const leaf = 'const leaf = () => 1';
  const entry = 'export function entry(n = leaf()) { return n }';
  for (const source of [
    ...['leaf()', 'entry()', 'class C { static { entry() } }', 'await tick()', 'eval("entry()")',
      'try { entry() } catch { log.push("caught") }'].map(line => [leaf, line, entry].join('\n')),
    ...['vi.mock("dep", () => ({entry}))', 'const setup = vi.hoisted(() => entry)',
      'vitest.unmock(entry())', 'jest.mock("dep", () => ({entry}))'].map(line => [leaf, entry, line].join('\n')),
    'const leaf = () => 1, keep = 2;\n' + entry,
    '// @ts-expect-error reason\n' + leaf + '\n' + entry,
    'function leaf() {}\nnamespace leaf { export const id = 1 }\n' + entry,
  ]) {
    const result = linter.verifyAndFix(source, config);
    assert.equal(result.output, source);
    assert.ok(result.messages.length && result.messages.every(d => d.messageId === 'unsafe' && !d.fix),
      source + '\n' + JSON.stringify(result.messages));
  }
});

test('trap: unsafe stepdown diagnostics must explain the risk without instructing a move', () => {
  const messages = linter.verify('const read = () => 1;\nread();\nexport function run() { return read() }', config);
  assert.equal(messages.length, 2);
  for (const diagnostic of messages) {
    assert.match(diagnostic.message, /initializer across executable code could change evaluation/u);
    assert.doesNotMatch(diagnostic.message, /\bmove\b|manually/iu);
  }
});
