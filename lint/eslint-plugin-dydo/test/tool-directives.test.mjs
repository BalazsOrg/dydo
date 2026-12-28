import assert from 'node:assert/strict';
import { test } from 'node:test';
import { above, fail, leading, lint, pass, verify } from './harness.mjs';

for (const [name, code, problem] of [
  ['an eslint-env comment', above('/* eslint-env node */'), '/* eslint-env */ comments are no longer supported.'],
  ['a disable-line comment over two lines', 'export const first = 0; /* eslint-disable-line no-console\n */\n',
    'eslint-disable-line comment should not span multiple lines.'],
]) {
  test(`contract: DR 074 §3, ${name}, which ESLint itself rejects, is no tool directive`, () => {
    const messages = lint(code, 'index.js');
    const found = messages.map((message) => `${message.ruleId}: ${message.messageId ?? message.message}`).sort();
    assert.deepEqual(found, ['dydo/comment-forms: form', `null: ${problem}`].sort());
  });
}

const unapplied = { linterOptions: { noInlineConfig: true, reportUnusedInlineConfigs: 'off' } };

const reports = (code) => lint(code, 'index.js', unapplied)
  .filter((message) => message.ruleId === 'dydo/comment-forms')
  .map((message) => [message.messageId, message.line]);

test('contract: DR 074 §3, a bare block disable is a tool directive, read with inline config off so it cannot hide its own report', () => {
  assert.deepEqual(reports(above('/* eslint-disable -- the vendor shim needs it */')), []);
});

test('contract: DR 074 §7, a path in a bare block disable reason fails, read with inline config off', () => {
  assert.deepEqual(reports(above('/* eslint-disable -- see src/a.ts */')), [['path', 2]]);
});

test('trap: DYD-2481, a path as a nested option key of an inline config fails, read with inline config off', () => {
  assert.deepEqual(reports(above('/* eslint no-restricted-imports: [2, {src/app/main: true}] */')), [['path', 2]]);
});

test('trap: DYD-2487, a path in an option of a braced inline config fails, read with inline config off', () => {
  assert.deepEqual(reports(above('/* eslint {no-restricted-imports: [2, "src/app/main"]} -- the vendor shim needs it */')), [['path', 2]]);
});

test('contract: DR 074 §7, a global setting ESLint does not read, holding a path, fails, read with inline config off', () => {
  assert.deepEqual(reports(above('/* global now:src/app/main */')), [['path', 2]]);
});

test('trap: DYD-2481, an element named __proto__ is no triple-slash directive and does not crash the rule', () => {
  assert.deepEqual(reports(leading('/// <__proto__ />')), [['form', 1]]);
  assert.deepEqual(reports(leading('/// <constructor path="x" />')), [['form', 1]]);
});

const typescriptEmitter = { options: [{ jsxEmitter: 'typescript', jsxRuntime: 'classic' }] };

const noBreakSpace = String.fromCodePoint(0xa0);

verify('contract: DR 074 §3, a TypeScript directive TypeScript honours is a tool directive', [
  pass('dyd-2293: a ts-check before the first token', leading('// @ts-check -- the fixture is typed'), { line: 1 }),
  fail('dyd-2293: a bare ts-check before the first token', leading('// @ts-check'), 'reason', { line: 1 }),
  pass('dyd-2306: an upper-case ts-check, which TypeScript lower-cases', leading('// @TS-CHECK -- the fixture is typed')),
  pass('a mixed-case ts-nocheck', leading('// @Ts-NoCheck -- vendored fixture')),
  pass('a ts-nocheck with a reason', leading('// @ts-nocheck -- vendored fixture')),
  fail('a ts-nocheck with a reason after a colon', leading('// @ts-nocheck: vendored fixture'), 'reason', { line: 1 }),
  fail('dyd-2312: a colon-only ts-nocheck', leading('// @ts-nocheck:'), 'reason', { line: 1 }),
  pass('a no-break space before ts-check', leading(`//${noBreakSpace}@ts-check -- the fixture is typed`)),
  pass('a ts-check after a shebang', `#!/usr/bin/env node\n// @ts-check -- the script is typed\nexport const first = 0;\n`),
  pass('a ts-check under another leading comment', `// @ts-nocheck -- vendored fixture\n// @ts-check -- the fixture is typed\nexport const first = 0;\n`),
  pass('a reference to types', leading('/// <reference types="node" /> -- the script runs on Node')),
  pass('a reference to scoped types', leading('/// <reference types="@types/node" resolution-mode="require" /> -- the script runs on Node')),
  pass('a reference to a lib', leading('/// <reference lib="es2015.promise" /> -- the shim needs promises')),
  pass('a no-default-lib reference', leading('/// <reference no-default-lib="true"/> -- the fixture brings its own lib')),
  fail('dyd-2472: a reference to a path, whose path the content bans read', leading('/// <reference path="./globals.d.ts" />'), 'path', { line: 1 }),
  fail('dyd-2472: a bare reference, which only espree parses', leading('/// <reference />'), 'form', { line: 1, parsers: ['js'] }),
  fail('a reference with an attribute TypeScript does not read, which only espree parses', leading('/// <reference src="x" />'), 'form', { line: 1, parsers: ['js'] }),
  fail('dyd-2479: a no-default-lib reference that is not true, which only espree parses', leading('/// <reference no-default-lib="false" />'), 'form', { line: 1, parsers: ['js'] }),
  fail('dyd-2479: a reference to types by a relative path', leading('/// <reference types="./src/types" />'), 'path', { line: 1 }),
  fail('dyd-2479: an extra reference attribute TypeScript does not define', leading('/// <reference types="node" memo="src/app/main" />'), 'form', { line: 1 }),
  fail('dyd-2481: a name attribute on a reference', leading('/// <reference types="node" name="src/app/main" />'), 'form', { line: 1 }),
  pass('a reference to types with a resolution mode', leading('/// <reference types="node" resolution-mode="import" /> -- the script runs on Node')),
  pass('an amd-module with its name', leading('/// <amd-module name="fixture" /> -- the loader names it')),
  pass('an amd-module with a slashed module name', leading('/// <amd-module name="vendor/fixture" /> -- the loader names it')),
  pass('an amd-dependency with its path', leading("/// <amd-dependency path='legacy' /> -- the loader needs it")),
  fail('an amd-dependency with a path the content bans read', leading("/// <amd-dependency path='./src/legacy' />"), 'path', { line: 1 }),
  pass('a jsx pragma in a doc comment', leading('/** @jsx h -- the view renders with Preact */'), typescriptEmitter),
  pass('dyd-2308: an upper-case jsxRuntime, which TypeScript lower-cases', leading('/* @JSXRUNTIME classic -- the view renders with Preact */'), typescriptEmitter),
  pass('a jsxImportSource pragma', leading('/** @jsxImportSource preact -- the view renders with Preact */'), typescriptEmitter),
  pass('a scoped jsxImportSource pragma', leading('/** @jsxImportSource @emotion/react -- the view renders with Emotion */'), typescriptEmitter),
  pass('a dotted jsx factory', leading('/** @jsx React.createElement -- the view renders with React */'), typescriptEmitter),
  fail('dyd-2476: a relative jsxImportSource, whose path the content bans read', leading('/** @jsxImportSource ./src/jsx */'), 'path', { line: 1 }),
  pass('a jsx pragma inside a sentence before the first token', leading('/* Built with @jsxImportSource preact -- the view renders with Preact */'), typescriptEmitter),
  fail('a jsx pragma inside a sentence with no reason', leading('/* Built with @jsxImportSource preact here. */'), 'reason', { line: 1, ...typescriptEmitter }),
  pass('a ts-expect-error', above('// @ts-expect-error -- vendor types')),
  fail('a bare ts-expect-error', above('// @ts-expect-error'), 'reason'),
  pass('dyd-2310: a short reason', above('// @ts-expect-error -- IE')),
  fail('dyd-2310: a short reason with no separator', above('// @ts-expect-error IE'), 'reason'),
  pass('dyd-2310: a described ts-ignore', above('// @ts-ignore -- Vendor parser treats the value as opaque.')),
  fail('dyd-2312: a colon-only ts-ignore', above('// @ts-ignore:'), 'reason'),
  pass('a ts-ignore in a block comment', above('/* @ts-ignore -- vendor types */')),
  fail('dyd-2310: a reason on the line above the directive, which DYD-2458 rules must sit on its line', above('/* Vendor declaration omits this property.\n * @ts-expect-error */'), 'reason'),
  fail('a reason over several lines with the directive last', above('/* the vendor typings omit this field,\n   see https://example.com/issues/12\n   @ts-expect-error -- until the vendor ships them */'), 'reason'),
  pass('a ts-ignore prefix, which TypeScript reads as ts-ignore', above('// @ts-ignored -- vendor types')),
  fail('a ts-check after the first token', above('// @ts-check'), 'form'),
  fail('dyd-2308: an upper-case jsxRuntime after the first token', above('/* @JSXRUNTIME classic */'), 'form'),
  fail('a ts-check in a block comment', leading('/* @ts-check */'), 'form', { line: 1 }),
  fail('a ts-checked, which TypeScript does not read', leading('// @ts-checked'), 'form', { line: 1 }),
  fail('an amd-module without its name', leading('/// <amd-module />'), 'form', { line: 1 }),
  fail('a triple-slash element TypeScript does not know', leading('/// <summary>Reads it.</summary>'), 'form', { line: 1 }),
  fail('dyd-2306: an upper-case ts-ignore, which TypeScript does not read', above('// @TS-IGNORE'), 'form'),
  fail('a ts-expect-error that is not on the last line', above('/* @ts-expect-error\n * the reason follows */'), 'form'),
  fail('a ts-expect-error after prose on its line', above('// see @ts-expect-error'), 'form'),
  fail('a path after a reference', leading('/// <reference types="node" /> see src/a.ts'), 'path', { line: 1 }),
  fail('a path in a ts-expect-error reason', above('// @ts-expect-error see src/a.ts'), 'path'),
  fail('a hash in a ts-ignore reason', above('// @ts-ignore since ab05c7f'), 'hash'),
  fail('a time word above a ts-expect-error', above('/* the vendor is currently wrong\n * @ts-expect-error */'), 'time-word'),
  fail('a path beside a jsx pragma', leading('/** @jsx h -- see src/a.ts */'), 'path', { line: 1 }),
]);

verify('contract: DYD-2458, a directive whose tool drops it once a reason follows is no tool directive', [
  fail('a Babel jsx pragma line in a doc comment', above('/** @jsx h */'), 'tag'),
  fail('a Babel jsx pragma with a reason, which Babel ignores', above('/* @jsx h -- the view renders with Preact */'), 'form'),
  fail('a Babel jsxRuntime pragma in a block comment', above('/* @jsxRuntime classic */'), 'form'),
  fail('a Babel jsxFrag pragma in a line comment', above('// @jsxFrag Fragment'), 'form'),
  fail('a Babel jsx pragma under prose', above('/**\n * Renders with Preact.\n * @jsx h\n */'), 'tag'),
  fail('a Babel scoped jsxImportSource in a line comment', above('// @jsxImportSource @emotion/react'), 'form'),
  fail('dyd-2476: a relative jsxImportSource in a line comment', above('// @jsxImportSource ./src/jsx'), 'form'),
  fail('a path beside a Babel jsx pragma', above('/**\n * Renders like src/app/view.\n * @jsx h\n */'), 'path'),
  fail('a node:coverage disable', above('/* node:coverage disable */'), 'form'),
  fail('a node:coverage enable', above('/* node:coverage enable */'), 'form'),
  fail('a node:coverage disable with a reason, which Node does not read', above('/* node:coverage disable -- the vendor branch */'), 'form'),
  fail('a webpack chunk name', "export const first = () => import(/* webpackChunkName: \"vendor-[request]\" */ './x.js');\n", 'form', { line: 1 }),
  fail('a webpack chunk name with a reason, which webpack cannot evaluate', "export const first = () => import(/* webpackChunkName: \"vendor\" -- the vendor chunk */ './x.js');\n", 'form', { line: 1 }),
  fail('dyd-2476: a webpack chunk name whose value holds a path', "export const first = () => import(/* webpackChunkName: \"src/chunk\" */ './x.js');\n", 'form', { line: 1 }),
  fail('a webpack ignore', "export const first = () => import(/* webpackIgnore: true */ './x.js');\n", 'form', { line: 1 }),
  fail('a webpack mode', "export const first = () => import(/* webpackMode: \"lazy-once\" */ './x.js');\n", 'form', { line: 1 }),
  fail('a source map URL', '//# sourceMappingURL=index.js.map\n', 'form', { line: 1 }),
  fail('a source map URL with a reason, which V8 drops', '//# sourceMappingURL=index.js.map -- the bundler writes it\n', 'form', { line: 1 }),
  fail('a legacy source map URL', '//@ sourceMappingURL=index.js.map\n', 'form', { line: 1 }),
  fail('a source map URL in a block comment', '/*# sourceMappingURL=index.js.map */\n', 'form', { line: 1 }),
  fail('a source URL', above('//# sourceURL=webpack://app/src/a.js'), 'form'),
  fail('a vite ignore', 'export const first = (name) => import(/* @vite-ignore */ name);\n', 'form', { line: 1 }),
  fail('a vite ignore with a reason, which Vite does not read', 'export const first = (name) => import(/* @vite-ignore -- the name is a vendor plugin */ name);\n', 'form', { line: 1 }),
  fail('a prettier ignore line', above('// prettier-ignore'), 'form'),
  fail('a prettier ignore block', above('/* prettier-ignore */'), 'form'),
  fail('a prettier ignore with a reason, which Prettier does not read', above('// prettier-ignore -- the table aligns by hand'), 'form'),
]);

verify('contract: DR 074 §3, a coverage hint the coverage tool honours is a tool directive', [
  pass('an istanbul ignore next', above('/* istanbul ignore next -- the vendor branch */')),
  pass('an istanbul ignore in a line comment', above('// istanbul ignore next -- the vendor branch')),
  pass('an istanbul ignore if', above('/* istanbul ignore if -- paranoid check */')),
  fail('an istanbul ignore with a reason after a colon', above('/* istanbul ignore if: paranoid check */'), 'reason'),
  pass('an istanbul ignore file', leading('/* istanbul ignore file -- vendored fixture */')),
  pass('a c8 ignore over three lines', above('/* c8 ignore next 3 -- the vendor branch */')),
  pass('a c8 ignore start', above('/* c8 ignore start -- the vendor branch */')),
  pass('a c8 ignore stop', above('/* c8 ignore stop -- the vendor branch ends */')),
  pass('a v8 ignore kept by the bundler', above('/* v8 ignore next -- @preserve */')),
  pass('a node:coverage ignore next, which c8 reads', above('/* node:coverage ignore next -- the vendor branch */')),
  pass('a node:coverage ignore next with a count, which c8 reads', above('/* node:coverage ignore next 2 -- the vendor branch */')),
  fail('a node:coverage ignore next without a reason', above('/* node:coverage ignore next */'), 'reason'),
  fail('an ignore word no tool reads', above('/* istanbul ignore nextline */'), 'form'),
  fail('an upper-case istanbul', above('/* Istanbul ignore next */'), 'form'),
  fail('a path in a coverage reason', above('/* c8 ignore next -- see src/a.ts */'), 'path'),
]);

verify('contract: DR 074 §3, a bundler, minifier or formatter annotation the tool honours is a tool directive', [
  pass('a pure annotation', 'export const first = /* #__PURE__ -- the bundler drops it unused */ Object.freeze({});\n'),
  pass('an at-sign pure annotation', 'export const first = /*@__PURE__ -- the bundler drops it unused*/ Object.freeze({});\n'),
  pass('a no-side-effects annotation', '/* #__NO_SIDE_EFFECTS__ -- the bundler drops unused calls */\nexport function first() {}\n', { line: 1 }),
  pass('a ReSharper suppression', above('// ReSharper disable once UnusedVariable -- the vendor shim reads it')),
  fail('a ReSharper suppression without a reason', above('// ReSharper disable once UnusedVariable'), 'reason'),
  fail('a pure annotation without its sigil', 'export const first = /* __PURE__ */ Object.freeze({});\n', 'form', { line: 1 }),
  fail('a ReSharper suppression in a block comment', above('/* ReSharper disable All */'), 'form'),
  fail('a path in a pure annotation reason', 'export const first = /* #__PURE__ see src/a.ts */ Object.freeze({});\n', 'path', { line: 1 }),
]);

verify('contract: DYD-1609 acceptance 4, a shebang is a tool directive and every other comment the parser exposes is read', [
  pass('a shebang', '#!/usr/bin/env node\nexport const first = 0;\n'),
  fail('prose in a function body', 'export function first() {\n  // prose\n  return 0;\n}\n', 'form', { line: 2 }),
  fail('prose after code on its line', 'export const first = 0; // prose\n', 'form', { line: 1 }),
  fail('prose in a class body', 'export class First {\n  /* prose */\n}\n', 'form', { line: 2 }),
  fail('prose at the end of the file', 'export const first = 0;\n// prose\n', 'form'),
  fail('prose in a JSX expression', 'export const first = <div>{/* prose */}</div>;\n', 'form', { line: 1, filename: { js: 'view.jsx', ts: 'view.tsx' } }),
  pass('a TODO in a JSX expression', 'export const first = <div>{/* TODO(remove-when: the vendor ships a slot) */}</div>;\n', { filename: { js: 'view.jsx', ts: 'view.tsx' } }),
  fail('prose in a .mjs file', '// prose\nexport const first = 0;\n', 'form', { line: 1, filename: 'module.mjs', parsers: ['js'] }),
  fail('prose in a .cjs file', '// prose\nmodule.exports = 0;\n', 'form', { line: 1, filename: 'script.cjs', parsers: ['js'] }),
  fail('a ts-check that is not the first comment after code', 'export const first = 0;\n// @ts-check\n// prose\n', [['form', 2], ['form', 3]]),
]);
