import { fail, pass, verify } from './harness.mjs';

const doc = '/** Reads the value. */';

const at = (template) => template.replace('{doc}', doc);

const line = (template) => template.split('\n').findIndex((text) => text.includes('{doc}')) + 1;

const published = (name, template, options = {}) => pass(name, at(template), options);

const off = (name, template, options = {}) => fail(name, at(template), 'surface', { line: line(template), ...options });

const examples = [
  published('an exported class in the "." target', '{doc}\nexport class Example {}\n'),
  published('an exported function', '{doc}\nexport function example() {}\n'),
  published('an exported const', '{doc}\nexport const example = 1;\n'),
  published('a second exported declarator', 'export const first = 1,\n  {doc}\n  second = 2;\n'),
  published('a default function', '{doc}\nexport default function () {}\n'),
  published('a default class', '{doc}\nexport default class {}\n'),
  published('a default expression', '{doc}\nexport default { value: 1 };\n'),
  published('a declaration exported by name', '{doc}\nconst example = 1;\nexport { example };\n'),
  published('a declaration exported as default', '{doc}\nfunction example() {}\nexport default example;\n'),
  published('a blank line between the doc comment and the declaration', '{doc}\n\nexport class Example {}\n'),
  published('a public method of an exported class', 'export class Example {\n  {doc}\n  read() {}\n}\n'),
  published('a static method', 'export class Example {\n  {doc}\n  static read() {}\n}\n'),
  published('a getter', 'export class Example {\n  {doc}\n  get value() { return 1; }\n}\n'),
  published('a class field', 'export class Example {\n  {doc}\n  value = 1;\n}\n'),
  published('a method of an exported class expression', 'export const Example = class {\n  {doc}\n  read() {}\n};\n'),
  published('a method of a default class', 'export default class {\n  {doc}\n  read() {}\n}\n'),
  published('a conditional types leaf', '{doc}\nexport declare function example(): void;\n', { filename: 'types/index.d.ts', parsers: ['ts'] }),
  published('a nested conditional import leaf', '{doc}\nexport function example() {}\n', { filename: 'esm/node.mjs' }),
  published('a conditional default leaf', '{doc}\nexport function example() {}\n', { filename: 'esm/index.mjs' }),
  published('a conditional require leaf', '{doc}\nexport function example() {}\n', { filename: 'cjs/index.cjs' }),
  published('a fallback array target', '{doc}\nexport function example() {}\n', { filename: 'fallback.js' }),
  published('a .mjs target', '{doc}\nexport function example() {}\n', { filename: 'module.mjs', parsers: ['js'] }),
  published('a .jsx target', '{doc}\nexport function Example() { return <div />; }\n', { filename: { js: 'view.jsx', ts: 'view.tsx' } }),
  published('a decorated exported class', '{doc}\n@sealed\nexport class Example {}\n', { parsers: ['ts'] }),
  published('a decorated method', 'export class Example {\n  {doc}\n  @logged\n  read() {}\n}\n', { parsers: ['ts'] }),
  published('a protected method', 'export class Example {\n  {doc}\n  protected read() {}\n}\n', { parsers: ['ts'] }),
  published('an abstract member', 'export abstract class Example {\n  {doc}\n  abstract read(): void;\n}\n', { parsers: ['ts'] }),
  published('an interface', '{doc}\nexport interface Example {}\n', { parsers: ['ts'] }),
  published('an interface member', 'export interface Example {\n  {doc}\n  value: string;\n}\n', { parsers: ['ts'] }),
  published('an interface method', 'export interface Example {\n  {doc}\n  read(): void;\n}\n', { parsers: ['ts'] }),
  published('a type alias', '{doc}\nexport type Example = string;\n', { parsers: ['ts'] }),
  published('a type literal member', 'export type Example = {\n  {doc}\n  value: string;\n};\n', { parsers: ['ts'] }),
  published('a nested type literal member', 'export interface Example {\n  inner: {\n    {doc}\n    value: string;\n  };\n}\n', { parsers: ['ts'] }),
  published('an enum', '{doc}\nexport enum Example { One }\n', { parsers: ['ts'] }),
  published('an enum member', 'export enum Example {\n  {doc}\n  One,\n}\n', { parsers: ['ts'] }),
  published('a function overload', '{doc}\nexport function example(value: string): void;\nexport function example(value: unknown) {}\n', { parsers: ['ts'] }),
  published('an exported namespace member', 'export namespace Example {\n  {doc}\n  export const value = 1;\n}\n', { parsers: ['ts'] }),
  published('dyd-4927: in CommonJS, an export chosen at run time', '{doc}\nfunction local() {}\nfunction read() {}\nmodule.exports = process.platform === "linux" ? local : read;\n', { filename: 'script.cjs' }),
  published('dyd-4927: in CommonJS, an export written under a condition', '{doc}\nfunction local() {}\nfunction read() {}\nif (process.platform === "linux") exports.read = local;\n', { filename: 'script.cjs' }),
  published('dyd-4927: in CommonJS, a function in an object that is exported by name', '{doc}\nfunction local() {}\nconst api = { read: local };\nmodule.exports = api;\n', { filename: 'script.cjs' }),
  published('dyd-4927: in CommonJS, a function copied to a second key', '{doc}\nfunction local() {}\nfunction read() {}\nexports.read = local;\nexports.load = exports.read;\nexports.read = read;\n', { filename: 'script.cjs' }),
  published('dyd-4927: in CommonJS, a method of a class', 'class Reader {\n  {doc}\n  read() {}\n}\nmodule.exports = Reader;\n', { filename: 'script.cjs' }),
  published('dyd-4927: in CommonJS, a function assigned where it is written', '{doc}\nexports.read = function () {};\n', { filename: 'script.cjs' }),
  published('dyd-2472: a destructured const exported by name', '{doc}\nconst { read } = api;\nexport { read };\n'),
  published('an ambient namespace member exported by assignment', 'declare namespace Example {\n  {doc}\n  function read(): void;\n}\nexport = Example;\n', { filename: 'types/index.d.ts', parsers: ['ts'] }),
  published('dyd-4933: export = of an object', '{doc}\nfunction read() {}\nexport = { read };\n', { parsers: ['ts'] }),
  published('dyd-4933: a type-only import before module.exports', 'import type { Options } from "./options";\n{doc}\nfunction read(options: Options) {}\nmodule.exports = read;\n', { parsers: ['ts'] }),
  published('dyd-4933: a method of a class that is assigned', 'module.exports = class Reader {\n  {doc}\n  read() {}\n};\n', { filename: 'script.cjs' }),
  published('dyd-4883: a function whose export is replaced', '{doc}\nfunction local() {}\nfunction read() {}\nexports.read = local;\nexports.read = read;\n', { filename: 'script.cjs' }),
  published('dyd-4933: a helper the file does not export, the price of the rule', '{doc}\nclass Helper {}\nexport const first = 0;\n'),
  published('dyd-4933: a helper of a CommonJS file, the price of the rule', '{doc}\nfunction helper() {}\nexports.read = 1;\n', { filename: 'script.cjs' }),
  published('a member of a namespace that is not exported', 'export namespace Example {\n  {doc}\n  const value = 1;\n}\n', { parsers: ['ts'] }),
  published('an assignment under a condition', 'if (process.env.CI) {\n  {doc}\n  exports.read = 1;\n}\n', { filename: 'script.cjs' }),
  published('dyd-4933: a method of the object module.exports takes', 'module.exports = {\n  {doc}\n  read() {},\n};\n', { filename: 'script.cjs' }),
  published('dyd-4933: a property of a default object', 'export default {\n  {doc}\n  value: 1,\n};\n'),
  published('dyd-4933: a property of an exported object', 'export const api = {\n  {doc}\n  value: 1,\n};\n'),
  published('dyd-4933: a function property deep in an object', 'export const api = {\n  files: {\n    {doc}\n    read: async () => 1,\n  },\n};\n'),
  published('dyd-4933: a getter of an object', 'export const api = {\n  {doc}\n  get value() { return 1; },\n};\n'),
  published('dyd-4933: an async method of an object', 'export const api = {\n  {doc}\n  async read() {},\n};\n'),
  published('dyd-4933: a computed key of an object', 'export const api = {\n  {doc}\n  [Symbol.iterator]() {},\n};\n'),
  published('dyd-4933: a method of a frozen object', 'module.exports = Object.freeze({\n  {doc}\n  read() {},\n});\n', { filename: 'script.cjs' }),
  published('dyd-4933: a member of a namespace', 'export namespace Example {\n  {doc}\n  export function read() {}\n}\n', { parsers: ['ts'] }),
  published('dyd-4933: a re-export', '{doc}\nexport { value } from "./other.js";\n'),
  published('dyd-4933: an export of everything', '{doc}\nexport * from "./other.js";\n'),
  published('dyd-4933: a call that defines an export', '{doc}\nObject.defineProperty(exports, "read", { value: 1 });\n', { filename: 'script.cjs' }),
  published('dyd-4933: a method of an object on one line', 'module.exports = { {doc} read() {} };\n', { filename: 'script.cjs' }),
  published('dyd-4933: an enum member on one line', 'export enum Example { {doc} One }\n', { parsers: ['ts'] }),
  published('dyd-4933: an interface member on one line', 'export interface Example { {doc} value: string }\n', { parsers: ['ts'] }),
  published('dyd-4933: a function with a TODO between', '{doc}\n// TODO(remove-when: Node 20 ends)\nexport function read() {}\n'),
  published('dyd-4933: an argument', 'export const first = Number({doc} 1);\n'),
];

verify('contract: DR 074 §6, in a file the exports map names, a doc comment passes on what is not private and not inside a function', examples);

const extension = (filename) => /(?:\.d)?\.[^.]+$/u.exec(filename)[0];

const unnamed = (filename = { js: '.js', ts: '.ts' }) => (typeof filename === 'string'
  ? `internal${extension(filename)}`
  : { js: `internal${extension(filename.js)}`, ts: `internal${extension(filename.ts)}` });

const distinct = [...new Map(examples.map((example) => [example.code, example])).values()];

verify('contract: DR 074 §6, in a file the exports map does not name, the same doc comments fail', distinct.map(({ name, code, filename, parsers }) => {
  const at = code.split('\n').findIndex((text) => text.includes(doc)) + 1;
  return fail(name, code, 'surface', { line: at, filename: unnamed(filename), ...(parsers ? { parsers } : {}) });
}));

verify('contract: DR 074 §6, a doc comment off the published surface fails', [
  off('a wildcard subpath target', '{doc}\nexport class Example {}\n', { filename: 'star/a.js' }),
  off('a wildcard target', '{doc}\nexport class Example {}\n', { filename: 'starred/a.js' }),
  off('a folder mapping', '{doc}\nexport class Example {}\n', { filename: 'folder/a.js' }),
  off('a target without ./', '{doc}\nexport class Example {}\n', { filename: 'bare.js' }),
  off('a nearest package.json without exports', '{doc}\nexport class Example {}\n', { filename: 'nested/index.js' }),
  off('a nearest package.json with only main', '{doc}\nexport class Example {}\n', { filename: 'main-only/index.js' }),
  off('a nearest package.json that does not parse', '{doc}\nexport class Example {}\n', { filename: 'broken/index.js' }),
  off('a private method', 'export class Example {\n  {doc}\n  #read() {}\n}\n'),
  off('a TypeScript private method', 'export class Example {\n  {doc}\n  private read() {}\n}\n', { parsers: ['ts'] }),
  off('a class inside a function body', 'export function example() {\n  {doc}\n  class Inner {}\n  return Inner;\n}\n'),
  off('a member of a class inside a function body', 'export function example() {\n  return class {\n    {doc}\n    read() {}\n  };\n}\n'),
  off('a property of an object in a function', 'export function example() {\n  return {\n    {doc}\n    value: 1,\n  };\n}\n'),
  off('a property of an object in a private field', 'export class Example {\n  #options = {\n    {doc}\n    value: 1,\n  };\n}\n'),
  off('a decorated private method', 'export class Example {\n  {doc}\n  @logged\n  private read() {}\n}\n', { parsers: ['ts'] }),
  off('a doc comment that ends an object', 'export const api = {\n  value: 1,\n  {doc}\n};\n'),
  off('a property on one line in a function', 'export const example = () => ({ {doc} value: 1 });\n'),
  off('a declaration in an arrow function', 'export const example = () => {\n  {doc}\n  const inner = 1;\n  return inner;\n};\n'),
  off('an assignment in a method', 'export class Example {\n  read() {\n    {doc}\n    this.value = 1;\n  }\n}\n'),
  off('a doc comment after code on its line', 'export const first = 0; {doc}\nexport class Example {}\n'),
  off('dyd-4927: in CommonJS, a function inside a function', 'function read() {\n  {doc}\n  function inner() {}\n  return inner;\n}\nmodule.exports = read;\n', { filename: 'script.cjs' }),
  off('dyd-4927: in CommonJS, a private method', 'class Reader {\n  {doc}\n  #read() {}\n}\nmodule.exports = Reader;\n', { filename: 'script.cjs' }),
  fail('a doc comment with prose between it and the class', '/** Reads the value. */\n// prose\nexport class Example {}\n', 'form'),
  fail('a doc comment with nothing after it', 'export const first = 0;\n/** Reads the value. */\n', 'surface'),
]);

const shaped = (name, comment, expect, options = {}) => (expect === 'pass'
  ? pass(name, `${comment}\nexport function example(value) { return value; }\n`, options)
  : fail(name, `${comment}\nexport function example(value) { return value; }\n`, expect, { line: 1, ...options }));

verify('contract: DR 074 §5, a published doc comment holds 2 summary lines and one line per @param, @returns or @throws', [
  shaped('two summary lines', '/**\n * Reads the value.\n * Returns it unchanged.\n */', 'pass'),
  shaped('every allowed tag on one line each', '/**\n * Reads the value.\n * Returns it unchanged.\n * @param value The value.\n * @returns The value.\n * @throws {TypeError} Never.\n */', 'pass'),
  shaped('dyd-2472: the return synonym, which the closed list does not name', '/**\n * Reads the value.\n * @return The value.\n */', 'tag'),
  shaped('dyd-2472: the exception synonym, which the closed list does not name', '/**\n * Reads the value.\n * @exception {TypeError} Never.\n */', 'tag'),
  shaped('an inline link in the summary', '/** Reads the value with {@link example}. */', 'pass'),
  shaped('a typed param', '/**\n * @param {string} value The value.\n */', 'pass'),
  shaped('three summary lines', '/**\n * Reads the value.\n * Returns it.\n * Never throws.\n */', 'summary-lines'),
  shaped('three summary lines around a blank line', '/**\n * Reads the value.\n *\n * Returns it.\n * Never throws.\n */', 'summary-lines'),
  shaped('a remarks tag', '/**\n * Reads the value.\n * @remarks It is fast.\n */', 'tag'),
  shaped('an example tag', '/**\n * Reads the value.\n * @example example(1)\n */', 'tag'),
  shaped('a deprecated tag', '/** @deprecated */', 'tag'),
  shaped('an arg tag, which the contract does not name', '/** @arg value The value. */', 'tag'),
  shaped('a type tag in JavaScript', '/** @type {number} */', 'tag'),
  shaped('a typedef tag', '/** @typedef {object} Example */', 'tag'),
  shaped('a param over two lines', '/**\n * @param value The value,\n *   unchanged.\n */', 'tag-lines'),
  shaped('a returns over two lines after a blank line', '/**\n * @returns The value.\n *\n * Unchanged.\n */', 'tag-lines'),
  shaped('a path in a published doc comment', '/** Reads src/app/value. */', 'path'),
  shaped('a time word in a published doc comment', '/** Reads the new value. */', 'time-word'),
  shaped('a URL and an issue in a published doc comment', '/** Reads the value, as DYD-1609 and https://example.com/a/b say. */', 'pass'),
]);
