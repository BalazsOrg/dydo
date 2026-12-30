import assert from 'node:assert/strict';
import { test } from 'node:test';
import vm from 'node:vm';
import dydo from 'eslint-plugin-dydo';
import { Linter, parser, typescript } from '../../../DynaDocs.Tests/coverage/ordering-tools.mjs';

const config = [dydo.configs.recommended, { files: ['**/*.ts'], languageOptions: { parser } }];

const exportsOf = (source) => {
  const { outputText } = typescript.transpileModule(source, {
    compilerOptions: { module: typescript.ModuleKind.CommonJS, target: typescript.ScriptTarget.ES2022 },
  });
  const module = { exports: {} };
  vm.runInNewContext(outputText, { module, exports: module.exports });
  return Object.keys(module.exports);
};

const fix = (lines) => {
  const source = lines.join('\n');
  const result = new Linter().verifyAndFix(source, config, { filename: 'commands.ts' });
  assert.deepEqual(exportsOf(result.output), exportsOf(source), 'the CommonJS build lists its exports in the same order');
  return { ...result, source };
};

const helper = 'export function helper() { return 7; }';
const execute = 'export function execute() { return helper(); }';
const hidden = 'function helper() { return 7; }';
const types = ['export type Id = string;', 'export interface Cart { id: Id }', 'export declare const cart: Cart;',
  'export { type Cart as Basket };', 'export default interface Shelf { carts: Cart[] }'];

for (const [name, lines] of [
  ['two functions', [helper, execute]],
  ['two arrows', ['export const helper = () => 7;', 'export const execute = () => helper() + 1;']],
  ['a default export', [helper, 'export default function execute() { return helper(); }']],
  ['a caller through a private function', [helper, 'function load() { return helper() + 1; }', 'export function execute() { return load() + 1; }']],
  ['an export list between the functions', [helper, 'export { execute };', 'function execute() { return helper(); }']],
]) {
  test(`trap: DYD-5222, the fix reordered the exports of a CommonJS build | ${name}: the order is reported and nothing moves`, () => {
    const { fixed, output, source, messages } = fix(lines);
    assert.equal(fixed, false);
    assert.equal(output, source);
    assert.ok(messages.length > 0);
    for (const { message } of messages) assert.match(message, /^Cannot safely reorder .*exports of a CommonJS build/u);
  });
}

test('edge: DYD-5222, a value exported between the functions keeps its place too | nothing moves across an exported constant', () => {
  const { fixed, messages } = fix([hidden, 'export const LIMIT = 5;', execute]);
  assert.equal(fixed, false);
  assert.match(messages[0].message, /exports of a CommonJS build/u);
});

for (const [name, lines, expected] of [
  ['one function is private', [hidden, execute], [execute, hidden]],
  ['a list below names both', [hidden, 'function execute() { return helper(); }', 'export { helper, execute };'],
    ['function execute() { return helper(); }', hidden, 'export { helper, execute };']],
  ['only types stand between', [hidden, ...types, execute], [execute, ...types, hidden]],
  ['the caller has overloads', [hidden, 'export function execute(n: number): number;', 'export function execute(n: string): number;', 'export function execute(n: unknown) { return helper(); }'],
    ['export function execute(n: number): number;', 'export function execute(n: string): number;', 'export function execute(n: unknown) { return helper(); }', hidden]],
  ['assignments to exports name both', [hidden, 'exports.helper = helper;', 'function execute() { return helper(); }', 'exports.execute = execute;'],
    ['function execute() { return helper(); }', 'exports.helper = helper;', hidden, 'exports.execute = execute;']],
]) {
  test(`edge: DYD-5222, a move that leaves the exports in order is still made | ${name}`, () => {
    const { output, messages } = fix(lines);
    assert.equal(output, expected.join('\n'));
    assert.deepEqual(messages, []);
  });
}
