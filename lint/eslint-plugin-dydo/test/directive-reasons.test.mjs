import assert from 'node:assert/strict';
import { test } from 'node:test';
import { typescript as ts } from '../../../DynaDocs.Tests/coverage/ordering-tools.mjs';
import { above, fail, leading, lint, pass, verify } from './harness.mjs';

const why = ' -- the vendor shim needs it';

const typescriptEmitter = { options: [{ jsxEmitter: 'typescript', jsxRuntime: 'classic' }] };

const kinds = [
  ['an eslint-disable', (reason) => above(`/* eslint-disable no-console${reason} */`)],
  ['a bare eslint-enable', (reason) => above(`/* eslint-enable${reason} */`)],
  ['an eslint-enable of one rule', (reason) => above(`/* eslint-enable no-console${reason} */`)],
  ['a line eslint-disable-next-line', (reason) => above(`// eslint-disable-next-line no-console${reason}`)],
  ['a block eslint-disable-next-line', (reason) => above(`/* eslint-disable-next-line no-console${reason} */`)],
  ['an eslint-disable-line', (reason) => `export const first = 0; // eslint-disable-line no-console${reason}\n`, { line: 1 }],
  ['an inline config', (reason) => above(`/* eslint no-console: "off"${reason} */`)],
  ['a global', (reason) => above(`/* global window${reason} */`)],
  ['a globals', (reason) => above(`/* globals window, document${reason} */`)],
  ['an exported', (reason) => above(`/* exported Example${reason} */`)],
  ['a ts-expect-error', (reason) => above(`// @ts-expect-error${reason}`)],
  ['a block ts-expect-error', (reason) => above(`/* @ts-expect-error${reason} */`)],
  ['a ts-ignore', (reason) => above(`// @ts-ignore${reason}`)],
  ['a ts-nocheck', (reason) => leading(`// @ts-nocheck${reason}`), { line: 1 }],
  ['a ts-check', (reason) => leading(`// @ts-check${reason}`), { line: 1 }],
  ['a reference to types', (reason) => leading(`/// <reference types="node" />${reason}`), { line: 1 }],
  ['a reference to a lib', (reason) => leading(`/// <reference lib="es2015.promise" />${reason}`), { line: 1 }],
  ['an amd-module', (reason) => leading(`/// <amd-module name="fixture" />${reason}`), { line: 1 }],
  ['an amd-dependency', (reason) => leading(`/// <amd-dependency path='legacy' />${reason}`), { line: 1 }],
  ['a leading jsx pragma', (reason) => leading(`/** @jsx h${reason} */`), { line: 1, ...typescriptEmitter }],
  ['a leading jsxImportSource pragma', (reason) => leading(`/** @jsxImportSource @emotion/react${reason} */`), { line: 1, ...typescriptEmitter }],
  ['an istanbul ignore', (reason) => above(`/* istanbul ignore next${reason} */`)],
  ['a c8 ignore', (reason) => above(`/* c8 ignore next 3${reason} */`)],
  ['a v8 ignore start', (reason) => above(`/* v8 ignore start${reason} */`)],
  ['a pure annotation', (reason) => `export const first = /* #__PURE__${reason} */ Object.freeze({});\n`, { line: 1 }],
  ['an at-sign pure annotation', (reason) => `export const first = /*@__PURE__${reason}*/ Object.freeze({});\n`, { line: 1 }],
  ['a no-side-effects annotation', (reason) => `/* #__NO_SIDE_EFFECTS__${reason} */\nexport function first() {}\n`, { line: 1 }],
];

verify('contract: DYD-2458, a tool directive with no reason fails, its content otherwise clean', kinds.map(([name, code, options]) =>
  fail(`${name} without a reason`, code(''), 'reason', options)));

verify('contract: DYD-2458, a tool directive with a one-line reason after its separator passes', kinds.map(([name, code, options]) =>
  pass(`${name} with a reason`, code(why), options)));

verify('contract: DYD-2458, a reason is at least one word with a letter, on the directive\'s own line, after the separator', [
  pass('a two-letter reason', above('/* eslint-disable no-console -- IE */')),
  pass('a reason after a longer separator', above('// eslint-disable-next-line no-console --- the vendor shim')),
  fail('a reason of a full stop', above('/* eslint-disable no-console -- . */'), 'reason'),
  fail('a separator with nothing after it', above('/* eslint-disable no-console --- */'), 'reason'),
  fail('a reason of digits only', above('// @ts-expect-error -- 42'), 'reason'),
  fail('a reason with no space after the separator', above('// @ts-expect-error --vendor'), 'reason'),
  fail('a reason with no separator', above('// @ts-expect-error IE'), 'reason'),
  fail('a reason after a colon', leading('// @ts-nocheck: vendored fixture'), 'reason', { line: 1 }),
  fail('a reason over two lines', above('/* eslint-disable no-console -- the vendor shim\n   needs it */'), 'reason'),
  fail('a reason on the line above a ts-expect-error', above('/* Vendor declaration omits this property.\n * @ts-expect-error */'), 'reason'),
  fail('a reason above a ts-expect-error that carries one', above('/* the vendor typings omit this field\n * @ts-expect-error -- until the vendor ships them */'), 'reason'),
  fail('a directive whose arguments run onto another line', above('/* eslint-disable no-console,\n   no-new -- the vendor shim */'), 'reason'),
  fail('two jsx pragmas in one comment', leading('/**\n * @jsx h -- the vendor factory\n * @jsxFrag Fragment -- the vendor fragment\n */'), 'reason', { line: 1, ...typescriptEmitter }),
  pass('a block directive that closes on the next line', above('/* eslint-disable no-console -- the vendor shim\n */')),
  pass('a jsx pragma alone in a doc block', leading('/**\n * @jsx h -- the vendor factory\n */'), { line: 1, ...typescriptEmitter }),
]);

verify('contract: DYD-2458 and DR 074 §7, a content ban still fails when the reason is valid', [
  fail('a path in the reason', above('/* eslint-disable no-console -- see src/a.ts */'), 'path'),
  fail('a time word in the reason', above('// @ts-expect-error -- the new typings lack it'), 'time-word'),
  fail('a hash in the reason', leading('/// <reference types="node" /> -- since ab05c7f'), 'hash', { line: 1 }),
  fail('a path in the arguments of an inline config', above('/* eslint no-restricted-imports: ["error", "src/app/main"] -- the vendor layout */'), 'path'),
  fail('a path in the arguments of an exported', above('/* exported Example, src/a.ts -- the vendor entry */'), 'path'),
  fail('a path in a reference', leading('/// <reference path="./globals.d.ts" /> -- the vendor globals'), 'path', { line: 1 }),
  fail('a relative jsxImportSource', leading('/** @jsxImportSource ./src/jsx -- the vendor runtime */'), 'path', { line: 1 }),
  fail('a time word in an inline config option', above('/* eslint no-restricted-syntax: [2, "new"] -- the vendor selector */'), 'time-word'),
]);

verify('trap: DYD-2571, a separator counts only after the directive and its arguments', [
  fail('a separator inside an amd-module name', leading('/// <amd-module name="widget -- compatibility" />'), 'reason', { line: 1 }),
  fail('a separator inside a reference to types', leading('/// <reference types="node -- vendor" />'), 'reason', { line: 1 }),
  fail('a separator in prose before a jsx pragma', leading('/* Vendor note -- retained @jsx h */'), 'reason', { line: 1, ...typescriptEmitter }),
  fail('a separator in prose before a jsxImportSource pragma', leading('/** Vendor note -- retained @jsxImportSource preact */'), 'reason', { line: 1, ...typescriptEmitter }),
  fail('a path inside an amd-dependency path that holds a separator', leading('/// <amd-dependency path="./src/legacy -- vendor" />'), 'path', { line: 1 }),
  pass('an amd-module with a reason after the element', leading('/// <amd-module name="widget" /> -- the loader names it'), { line: 1 }),
  pass('a jsx pragma with prose before it and a reason after it', leading('/* Built with @jsx h -- the view renders with Preact */'), { line: 1, ...typescriptEmitter }),
  pass('a ts-ignore prefix with a reason', above('// @ts-ignored -- vendor types')),
]);

const babelEmitter = { options: [{ jsxEmitter: 'babel' }] };

verify('trap: DYD-2581, a leading JSX pragma follows the declared emitter, never the extension or the parser', [
  fail('a reasoned jsx doc pragma at the head of a .jsx file, no emitter declared', leading('/** @jsx h -- Preact supplies the factory */'), 'jsx-pragma', { line: 1, filename: 'view.jsx' }),
  fail('a reasoned jsx pragma at the head of a .tsx file, no emitter declared', leading('/** @jsx h -- Preact supplies the factory */'), 'jsx-pragma', { line: 1, filename: 'view.tsx', parsers: ['ts'] }),
  fail('a reasoned jsxRuntime pragma at the head of a .mjs file, no emitter declared', leading('/* @jsxRuntime classic -- Preact supplies the factory */'), 'jsx-pragma', { line: 1, filename: 'module.mjs', parsers: ['js'] }),
  fail('a reasoned jsx pragma at the head of a .tsx file built by Babel', leading('/** @jsx h -- Preact supplies the factory */'), 'jsx-pragma', { line: 1, filename: 'view.tsx', parsers: ['ts'], ...babelEmitter }),
  fail('a jsx pragma without a reason at the head of a .jsx file built by Babel', leading('/* @jsx h */'), 'jsx-pragma', { line: 1, filename: 'view.jsx', ...babelEmitter }),
  pass('a reasoned jsx pragma at the head of a .jsx file built by tsc', leading('/* @jsx h -- Preact supplies the factory */'), { line: 1, filename: 'view.jsx', ...typescriptEmitter }),
  pass('a reasoned jsxImportSource pragma at the head of a .tsx file built by tsc', leading('/** @jsxImportSource preact -- Preact supplies the runtime */'), { line: 1, filename: 'view.tsx', parsers: ['ts'], ...typescriptEmitter }),
  fail('a jsx pragma without a reason at the head of a .tsx file built by tsc', leading('/** @jsx h */'), 'reason', { line: 1, filename: 'view.tsx', parsers: ['ts'], ...typescriptEmitter }),
  fail('a path in a jsxImportSource with no emitter declared', leading('/** @jsxImportSource ./src/jsx -- the vendor runtime */'), 'path', { line: 1, filename: 'view.jsx' }),
  fail('a path in a jsxImportSource built by Babel', leading('/** @jsxImportSource ./src/jsx -- the vendor runtime */'), 'path', { line: 1, filename: 'view.jsx', ...babelEmitter }),
  fail('a jsx pragma after the first token, built by tsc', above('/* @jsx h -- the view renders with Preact */'), 'form', typescriptEmitter),
]);

const unapplied = { linterOptions: { noInlineConfig: true, reportUnusedInlineConfigs: 'off' } };

const reports = (code) => lint(code, 'index.js', unapplied)
  .filter((message) => message.ruleId === 'dydo/comment-forms')
  .map((message) => [message.messageId, message.line]);

test('contract: DYD-2458, a bare block disable without a reason fails, read with inline config off so it cannot hide its own report', () => {
  assert.deepEqual(reports(above('/* eslint-disable */')), [['reason', 2]]);
  assert.deepEqual(reports(above(`/* eslint-disable${why} */`)), []);
});

const applied = (code) => lint(code, 'internal.js', { rules: { 'no-console': 'error', 'no-undef': 'error', 'no-unused-vars': 'error' } },
  { languageOptions: { sourceType: 'script', globals: { console: 'readonly' } } })
  .map((message) => `${message.ruleId}:${message.line}`);

test('contract: DYD-2458, ESLint still honours each directive kind with a reason appended', () => {
  assert.deepEqual(applied('console.log(1);\nwindow.x = 1;\nfunction Example() {}\n'), ['no-console:1', 'no-undef:2', 'no-unused-vars:3']);
  assert.deepEqual(applied(`/* eslint-disable no-console${why} */\nconsole.log(1);\n`), []);
  assert.deepEqual(applied(`/* eslint-disable no-console${why} */\nconsole.log(1);\n/* eslint-enable no-console${why} */\nconsole.log(2);\n`), ['no-console:4']);
  assert.deepEqual(applied(`console.log(1); // eslint-disable-line no-console${why}\n`), []);
  assert.deepEqual(applied(`// eslint-disable-next-line no-console${why}\nconsole.log(1);\n`), []);
  assert.deepEqual(applied(`/* eslint no-console: "off"${why} */\nconsole.log(1);\n`), []);
  assert.deepEqual(applied(`/* global window${why} */\nwindow.x = 1;\n`), []);
  assert.deepEqual(applied(`/* globals window, document${why} */\nwindow.x = document;\n`), []);
  assert.deepEqual(applied(`/* exported Example${why} */\nfunction Example() {}\n`), []);
});

const typeErrors = (fileName, code, options = {}) => {
  const host = ts.createCompilerHost({});
  const read = host.getSourceFile;
  host.getSourceFile = (file, version) => (file === fileName ? ts.createSourceFile(file, code, version, true) : read(file, version));
  host.fileExists = (file) => file === fileName;
  const program = ts.createProgram([fileName], { noEmit: true, strict: true, noLib: true, types: [], ...options }, host);
  return program.getSemanticDiagnostics(program.getSourceFile(fileName)).map((diagnostic) => diagnostic.code);
};

const pragmas = (code) => {
  const file = ts.createSourceFile('view.tsx', code, ts.ScriptTarget.Latest, true, ts.ScriptKind.TSX);
  return [...file.pragmas].map(([name, value]) => [name, value.arguments]);
};

test('contract: DYD-2458, TypeScript still honours each directive kind with a reason appended', () => {
  const wrong = 'const value: number = "x";\n';
  assert.deepEqual(typeErrors('index.ts', wrong), [2322]);
  assert.deepEqual(typeErrors('index.ts', `// @ts-expect-error${why}\n${wrong}`), []);
  assert.deepEqual(typeErrors('index.ts', `/* @ts-expect-error${why} */\n${wrong}`), []);
  assert.deepEqual(typeErrors('index.ts', `// @ts-ignore${why}\n${wrong}`), []);
  assert.deepEqual(typeErrors('index.ts', `// @ts-nocheck${why}\n${wrong}`), []);
  assert.deepEqual(typeErrors('index.js', 'const value = 1;\nvalue.nope();\n', { allowJs: true }), []);
  assert.deepEqual(typeErrors('index.js', `// @ts-check${why}\nconst value = 1;\nvalue.nope();\n`, { allowJs: true }), [2339]);
  const info = ts.preProcessFile(`/// <reference types="node" />${why}\n/// <reference lib="es2015" />${why}\n`, true, true);
  assert.deepEqual([info.typeReferenceDirectives.map((reference) => reference.fileName), info.libReferenceDirectives.map((reference) => reference.fileName)], [['node'], ['es2015']]);
  const amd = ts.createSourceFile('index.ts', `/// <amd-module name="fixture" />${why}\n/// <amd-dependency path="legacy" />${why}\n`, ts.ScriptTarget.Latest, true);
  assert.deepEqual([amd.moduleName, amd.amdDependencies.map((dependency) => dependency.path)], ['fixture', ['legacy']]);
  assert.deepEqual(pragmas(`/** @jsx h${why} */\n/** @jsxImportSource preact${why} */\nexport {};\n`),
    [['jsx', { factory: 'h' }], ['jsximportsource', { factory: 'preact' }]]);
});
