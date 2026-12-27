import assert from 'node:assert/strict';
import { test } from 'node:test';
import dydo from 'eslint-plugin-dydo';
import { Linter, parser } from '../../../DynaDocs.Tests/coverage/ordering-tools.mjs';

const config = [dydo.configs.recommended, { rules: { 'dydo/comment-forms': 'off' } }, { files: ['**/*.{ts,tsx}'], languageOptions: { parser }, rules: { 'no-console': 'error' } }];

function check(source, expected, filename = 'cart.ts') {
  const lint = new Linter();
  const options = { filename };
  const messages = lint.verify(source, config, options);
  assert.ok(messages.length > 0, `missing stepdown diagnostic for ${source}`);
  for (const message of messages) {
    assert.equal(message.ruleId, 'dydo/stepdown', message.message);
    assert.equal(message.severity, 2);
  }
  const result = lint.verifyAndFix(source, config, options);
  assert.equal(result.output, expected ?? source);
  assert.equal(result.fixed, expected !== undefined);
  if (expected === undefined) {
    assert.deepEqual(result.messages, messages);
    for (const message of messages) {
      assert.equal(message.fix, undefined);
      assert.match(message.message, /cannot safely reorder/i);
      assert.doesNotMatch(message.message, /(?:^|\. )move |manually/i);
    }
  } else {
    const fix = messages.find(message => message.fix)?.fix;
    assert.ok(fix, 'expected a complete caller-first edit');
    assert.equal(source.slice(0, fix.range[0]) + fix.text + source.slice(fix.range[1]), expected);
    assert.deepEqual(result.messages, []);
    assert.equal(lint.verifyAndFix(expected, config, options).fixed, false);
  }
  return result;
}

// Job: contract: typescript.md dydo/stepdown, callers precede shared helpers and recursive groups stay together
test('a shared helper follows both callers and the recursive pair stays together', () => {
  const price = 'const price = () => 1;';
  const left = 'function left() { return price() + right(); }';
  const right = 'function right() { return left(); }';
  const total = 'export function total() { return left() + price(); }';
  check([price, left, total, right].join('\n'), [total, left, right, price].join('\n'));
});

// Job: contract: typescript.md dydo/stepdown, a move that could read an uninitialized binding stays diagnostic-only
for (const [risk, statement] of [
  ['direct read', 'const startingPrice = price();'],
  ['indirect read', 'load(() => price());'],
  ['class initialization', 'class Cart { static initial = price(); }'],
]) {
  test(`do not move a helper past a possible ${risk}`, () => {
    check(`const price = () => 1;\n${statement}\nexport const total = () => price();`);
  });
}

// Job: trap: callback arguments count as calls, and a shared helper must follow its last caller
test('callback order and the position of a top-level effect survive reordering', () => {
  const header = 'export const log = [];';
  const shared = 'function shared(n) { log.push(n); return n * 2 }';
  const left = 'function left(n) { return shared(n + 1) }';
  const right = 'function right(n) { return shared(n) }';
  const entry = 'export function entry(n) { return [right, left].map(f => f(n)) }';
  const other = 'export function other() { return left(2) }';
  const effect = 'log.push(entry(0))';
  check([header, shared, effect, left, entry, right, other].join('\n'),
    [header, entry, effect, other, right, left, shared].join('\n'));
});

// Job: trap: automatic semicolon insertion can join a relocated arrow to a following array
test('a recursive pair below its aliased caller ends before the array expression', () => {
  const odd = 'const odd = n => !!n && even(n - 1)';
  const even = 'const even = n => !n || odd(n - 1)';
  const entry = 'function run(n) { return even(n) }';
  const header = "'use client'\nexport const log = [];";
  const footer = '[0, 1].forEach(n => log.push(run(n)))\nexport { run as entry }';
  check([header, odd, even, entry, footer].join('\n'), [header, entry, even, odd + ';', footer].join('\n'));
});

// Job: trap: moving an overloaded function alone strands its signatures and documentation
test('documentation and overloads travel with the implementation', () => {
  const pick = '/** Identity. */\nfunction pick(n: number): number;\nfunction pick(n: unknown) { return n }';
  const alias = 'type Value = typeof pick;';
  const read = 'export default function read() { return pick(3) }';
  check([pick, alias, read].join('\n'), [read, alias, pick].join('\n'));
});

// Job: trap: a default arrow must keep the live binding across reassignment
test('the exported arrow reads the same reassigned function', () => {
  const leaf = 'let leaf = function (n) { return n * 2 }';
  const entry = 'export default n => leaf(n)';
  const update = 'leaf = n => n + 3';
  check([leaf, entry, update].join('\n'), [entry, leaf, update].join('\n'));
});

// Job: trap: DYD-2976, shadowed, type-only and returned references are not calls
for (const source of [
  'export function leaf() { return 1 }\nexport function run(leaf: () => number) { return leaf() }',
  'export function run(leaf: typeof leafType) { return leaf() }\nfunction other() { return leaf() + leafType() }\nfunction leaf() { return 1 }\nfunction leafType() { return 2 }',
  ...['function getEntry() { return entry }', 'const getEntry = () => entry',
    'function getEntry() { return entry as () => number }'].map(provider => 'export function entry() { return 1 }\n' + provider),
]) {
  test(`do not invent a caller in ${source}`, () => {
    assert.deepEqual(new Linter().verify(source, config, { filename: 'entry.ts' }), []);
  });
}

// Job: trap: DYD-2976, excluding returned functions must not exclude calls or callback arguments
for (const caller of ['function run() { return entry() }', 'const run = () => [0].map(entry)']) {
  test(`recognize the caller in ${caller}`, () => {
    const entry = 'export function entry() { return 1 }';
    check(entry + '\n' + caller, caller + '\n' + entry);
  });
}

const leaf = 'const leaf = () => 1';
const entry = 'export function entry(n = leaf()) { return n }';

// Job: trap: a lexical move can change early reads, hoisted effects or the target of a directive
for (const source of [
  ...['leaf()', 'entry()', 'class C { static { entry() } }', 'await tick()', 'eval("entry()")',
    'try { entry() } catch { log.push("caught") }'].map(line => [leaf, line, entry].join('\n')),
  ...['vi.mock("dep", () => ({entry}))', 'const setup = vi.hoisted(() => entry)',
    'vitest.unmock(entry())', 'jest.mock("dep", () => ({entry}))'].map(line => [leaf, entry, line].join('\n')),
  'const leaf = () => 1, keep = 2;\n' + entry,
  '// @ts-expect-error reason\n' + leaf + '\n' + entry,
  '// eslint-disable-next-line no-console\nconst leaf = () => console.log(1)\n' + entry,
  'function leaf() {}\nnamespace leaf { export const id = 1 }\n' + entry,
  leaf + ' // belongs here\n' + entry,
]) {
  test(`explain the hazard without offering a move in ${source}`, () => check(source));
}

// Job: trap: unsafe diagnostics told users to perform an unsafe move by hand
test('explain the initializer risk for both displaced declarations', () => {
  const result = check('const read = () => 1;\nread();\nexport function run() { return read() }');
  assert.equal(result.messages.length, 2);
  for (const { message } of result.messages) {
    assert.match(message, /initializer across executable code/i);
    assert.doesNotMatch(message, /\bmove\b|manually/i);
  }
});
