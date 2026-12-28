import assert from 'node:assert/strict';
import { test } from 'node:test';
import dydo from 'eslint-plugin-dydo';
import { Linter, parser } from '../../../DynaDocs.Tests/coverage/ordering-tools.mjs';

const config = [dydo.configs.recommended, { rules: { 'dydo/comment-forms': 'off' } }, { files: ['**/*.ts'], languageOptions: { parser } }];

const fixed = (parts, filename) => {
  const { output, messages } = new Linter().verifyAndFix(parts.join('\n'), config, { filename });
  assert.deepEqual(messages, []);
  assert.equal(new Linter().verifyAndFix(output, config, { filename }).fixed, false, 'the second pass changes nothing');
  return output;
};

const refused = (parts, filename, reason) => {
  const { output, fixed: changed, messages } = new Linter().verifyAndFix(parts.join('\n'), config, { filename });
  assert.equal(changed, false);
  assert.equal(output, parts.join('\n'));
  assert.ok(messages.length > 0);
  for (const { message } of messages) assert.match(message, reason);
};

const helper = 'function helper(n) { return n }';
const byNumber = '/**\n * @overload\n * @param {number} v\n * @returns {number}\n */';
const byText = '/**\n * @overload\n * @param {string} v\n * @returns {string}\n */';
const pick = '/** @param {any} v */\nfunction pick(v) { return v }';
const run = 'export function run() { return use(pick(3)) }';

const bare = 'export default function';
const named = 'export default function total';
for (const [name, first, second, last] of [
  ['without a name', bare, bare, bare], ['with a name', named, named, named], ['named by its implementation alone', bare, bare, named],
  ['named from its second signature on', bare, named, named],
]) {
  test(`trap: DYD-4957 and DYD-5102, the fix moved a default export away from its overload signatures | a default export ${name} takes its signatures along`, () => {
    const signatures = [`${first} (n: number): number;`, '', `${second} (n: string): string;`, ''];
    const implementation = `${last} (n: any): any { return use(helper(n)) }`;
    const typed = 'function helper(n: unknown) { return n }';
    assert.equal(fixed([typed, ...signatures, implementation], 'cart.ts'), [...signatures, implementation, typed].join('\n'));
  });
}

test('trap: DYD-4957, a blank line between @overload comments left them behind for another function | every @overload comment travels with its function', () => {
  for (const gap of [[], ['']]) {
    const overloaded = [byText, ...gap, byNumber, ...gap, pick];
    assert.equal(fixed([...overloaded, '', run], 'cart.js'), [run, '', ...overloaded].join('\n'));
  }
});

test('contract: typescript.md dydo/stepdown, an unsafe move is reported and not made | an @overload comment above a file directive cannot travel', () => {
  refused([byText, '/* @license MIT */', pick, run], 'cart.js', /types its function could change its target/i);
});

for (const [name, above] of [
  ['the environment of Jest', ['/** @jest-environment jsdom', ' * @param {number} v */']],
  ['a license', ['/** @license MIT', ' * @type {(v: number) => number} */']],
  ['the environment of Jest and a type definition', ['/** @jest-environment jsdom', ' * @typedef {{ sum: number }} Cart', ' * @param {number} v */']],
  ['a finished callback, above a blank line', ['/** @callback Rate', ' * @returns {number}', ' * @param {number} v */', '']],
  ['a type definition, above a blank line', ['/** @typedef {{ sum: number }} Cart', ' * @param {number} v */', '']],
  ['nothing else, above a blank line', ['/** @param {number} v */', '']],
  ['nothing else, above a file directive', ['/** @returns {number} */', '/* @flow */']],
]) {
  test(`trap: DYD-5103 and DYD-5101, a comment that stayed behind had typed the function | nothing moves when it holds types and ${name}`, () => {
    refused([...above, 'function pick(v) { return v }', run], 'cart.js', /types its function could change its target/i);
  });
}

for (const [tag, definition] of [
  ['@typedef', '/** @typedef {{ sum: number }} Cart */'],
  ['@callback', '/**\n * @callback Rate\n * @param {number} sum\n * @returns {number}\n */'],
]) {
  test(`edge: DYD-5103, a type definition alone belongs to the file | a ${tag} stays and the functions are ordered`, () => {
    const total = 'export function total() { return use(helper(1)) }';
    assert.equal(fixed([definition, '', helper, total], 'cart.js'), [definition, '', total, helper].join('\n'));
  });
}

test('edge: DYD-4957, only the comments of the function itself travel | an ordinary comment above a blank line stays where it is', () => {
  assert.equal(fixed(['// The cart.', '', helper, 'export function total() { return use(helper(1)) }'], 'cart.js'),
    ['// The cart.', '', 'export function total() { return use(helper(1)) }', helper].join('\n'));
});

for (const directive of ['/** @jest-environment jsdom */', '// @vitest-environment jsdom', '/* @flow */']) {
  test(`trap: DYD-4957, a directive for the whole file moved down with the first function | ${directive} stays first`, () => {
    const title = 'function title() { return document.title }';
    const read = 'export function read() { return use(title()) }';
    assert.equal(fixed([directive, title, read], 'page.js'), [directive, read, title].join('\n'));
  });
}

test('trap: DYD-4957, a fix reversed a pair of coverage directives | a node:coverage range is not reordered', () => {
  refused(['/* node:coverage disable */', helper, '/* node:coverage enable */', 'export function total() { return use(helper(1)) }'],
    'cart.js', /scoped directive could change its target/i);
});
