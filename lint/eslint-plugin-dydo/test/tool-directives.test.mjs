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
  assert.deepEqual(reports(above('/* eslint-disable */')), []);
});

test('contract: DR 074 §7, a path in a bare block disable reason fails, read with inline config off', () => {
  assert.deepEqual(reports(above('/* eslint-disable -- see src/a.ts */')), [['path', 2]]);
});

const formFeed = String.fromCodePoint(0x0c);
const noBreakSpace = String.fromCodePoint(0xa0);
const byteOrderMark = String.fromCodePoint(0xfeff);
const nextLine = String.fromCodePoint(0x85);

verify('contract: DR 074 §3, an ESLint directive ESLint honours is a tool directive', [
  pass('a block disable', above('/* eslint-disable no-console */')),
  pass('dyd-2308: a bare enable', above('/* eslint-enable */')),
  pass('an enable with a reason', above('/* eslint-enable no-console -- the shim ends here */')),
  pass('an inline config', above('/* eslint no-console: "off" */')),
  pass('dyd-2308: an inline severity override with a reason', above('/* eslint @typescript-eslint/ban-ts-comment: off -- the vendor shim needs it */')),
  pass('dyd-2317: a form feed after the directive word', above(`/*eslint${formFeed}no-console: off*/`)),
  pass('dyd-2317: a no-break space after the directive word', above(`/*eslint${noBreakSpace}no-console: off*/`)),
  pass('dyd-2317: a no-break space after a disable', above(`/* eslint-disable${noBreakSpace}no-console */`)),
  pass('dyd-2317: a byte order mark after the directive word', above(`/*eslint${byteOrderMark}no-console: off*/`)),
  pass('dyd-2317: a form feed in a disable-next-line comment', above(`// eslint-disable-next-line${formFeed}no-console`)),
  pass('a global', above('/* global window */')),
  pass('a globals', above('/* globals window, document */')),
  pass('an exported', above('/* exported Example */')),
  pass('a line disable-next-line', above('// eslint-disable-next-line no-console')),
  pass('a block disable-next-line', above('/* eslint-disable-next-line no-console */')),
  pass('a disable-line after code', 'export const first = 0; // eslint-disable-line no-console\n'),
  pass('a block disable-line after code', 'export const first = 0; /* eslint-disable-line no-console */\n'),
  pass('dyd-2306: a disable of a plugin rule, whose name holds a slash', above('/* eslint-disable @typescript-eslint/no-explicit-any -- vendor types */')),
  pass('a disable of no-new, whose name holds a time word', above('/* eslint-disable no-new -- the vendor API runs on construction */')),
  pass('dyd-2310: two separators', above('/* eslint-disable-next-line @typescript-eslint/ban-ts-comment --  -- This fixture mirrors the vendor shim. */')),
  pass('dyd-2308: a reason over two lines', above('/* eslint-disable no-console -- the vendor shim\n   needs it */')),
  pass('dyd-2306: an enable inside a described disable', 'export const first = 0;\n/* eslint-disable no-console -- the vendor shim */\nconsole.log(first);\n/* eslint-enable */\n'),
  pass('a reason that holds an issue, a DR and a URL', above('/* eslint-disable no-console -- DYD-2458 under DR 074, see https://example.com/a/b */')),
  fail('a line comment ESLint reads as no directive', above('// eslint-disable no-console'), 'form'),
  fail('a line global', above('// global window'), 'form'),
  fail('an upper-case directive word', above('/* ESLINT-disable */'), 'form'),
  fail('dyd-2317: a next-line character is no ECMAScript whitespace', above(`/*eslint${nextLine}no-console: off*/`), 'form'),
  fail('a directive word inside a doc comment', 'export const first = 0;\n/** eslint-disable */\nconst second = 1;\n', 'surface'),
  fail('a directive word after prose', above('/* Disable it: eslint-disable no-console */'), 'form'),
  fail('a path in the reason', above('/* eslint-disable no-console -- see src/a.ts */'), 'path'),
  fail('a hash in the reason', above('// eslint-disable-next-line no-console -- since ab05c7f'), 'hash'),
  fail('a time word in the reason', above('/* eslint-disable no-console -- the new shim */'), 'time-word'),
  fail('a file:line in a reason over two lines', above('/* eslint-disable no-console -- the shim\n   at Name.cs:42 */'), 'file-line'),
]);

verify('contract: DR 074 §3, a TypeScript directive TypeScript honours is a tool directive', [
  pass('dyd-2293: a bare ts-check before the first token', leading('// @ts-check'), { line: 1 }),
  pass('dyd-2306: an upper-case ts-check, which TypeScript lower-cases', leading('// @TS-CHECK')),
  pass('a mixed-case ts-nocheck', leading('// @Ts-NoCheck')),
  pass('a ts-nocheck with a reason', leading('// @ts-nocheck: vendored fixture')),
  pass('dyd-2312: a colon-only ts-nocheck', leading('// @ts-nocheck:')),
  pass('a no-break space before ts-check', leading(`//${noBreakSpace}@ts-check`)),
  pass('a ts-check after a shebang', `#!/usr/bin/env node\n// @ts-check\nexport const first = 0;\n`),
  pass('a ts-check under another leading comment', `// @ts-nocheck\n// @ts-check\nexport const first = 0;\n`),
  pass('a reference to types', leading('/// <reference types="node" />')),
  pass('a reference to a path, whose path is the directive', leading('/// <reference path="./globals.d.ts" />')),
  pass('an amd-module with its name', leading('/// <amd-module name="fixture" />')),
  pass('an amd-dependency with its path', leading("/// <amd-dependency path='legacy' />")),
  pass('a jsx pragma in a doc comment', leading('/** @jsx h */')),
  pass('dyd-2308: an upper-case jsxRuntime, which TypeScript lower-cases', leading('/* @JSXRUNTIME classic */')),
  pass('a jsxImportSource pragma', leading('/** @jsxImportSource preact */')),
  pass('a jsx pragma inside a sentence before the first token', leading('/* Built with @jsxImportSource preact here. */')),
  pass('a bare ts-expect-error', above('// @ts-expect-error')),
  pass('dyd-2310: a short reason', above('// @ts-expect-error IE')),
  pass('dyd-2310: a described ts-ignore', above('// @ts-ignore -- Vendor parser treats the value as opaque.')),
  pass('dyd-2312: a colon-only ts-ignore', above('// @ts-ignore:')),
  pass('a ts-ignore in a block comment', above('/* @ts-ignore */')),
  pass('dyd-2310: a reason on the line above the directive', above('/* Vendor declaration omits this property.\n * @ts-expect-error */')),
  pass('a reason over several lines with the directive last', above('/* the vendor typings omit this field,\n   see https://example.com/issues/12\n   @ts-expect-error -- until the vendor ships them */')),
  pass('a ts-ignore prefix, which TypeScript reads as ts-ignore', above('// @ts-ignored')),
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

verify('contract: DR 074 §3, a JSX pragma Babel honours is a tool directive anywhere', [
  pass('a jsx pragma line in a doc comment', above('/** @jsx h */')),
  pass('a jsxRuntime pragma in a block comment', above('/* @jsxRuntime classic */')),
  pass('a jsxFrag pragma in a line comment', above('// @jsxFrag Fragment')),
  pass('a jsx pragma under prose', above('/**\n * Renders with Preact.\n * @jsx h\n */')),
  fail('a jsx pragma with prose after it on its line', above('/* @jsx h for Preact */'), 'form'),
  fail('a path beside a Babel jsx pragma', above('/**\n * Renders like src/view.\n * @jsx h\n */'), 'path'),
]);

verify('contract: DR 074 §3, a coverage hint the coverage tool honours is a tool directive', [
  pass('an istanbul ignore next', above('/* istanbul ignore next */')),
  pass('an istanbul ignore in a line comment', above('// istanbul ignore next')),
  pass('an istanbul ignore with a reason', above('/* istanbul ignore if: paranoid check */')),
  pass('an istanbul ignore file', leading('/* istanbul ignore file */')),
  pass('a c8 ignore over three lines', above('/* c8 ignore next 3 */')),
  pass('a c8 ignore start', above('/* c8 ignore start */')),
  pass('a c8 ignore stop', above('/* c8 ignore stop */')),
  pass('a v8 ignore kept by the bundler', above('/* v8 ignore next -- @preserve */')),
  pass('a node:coverage ignore next', above('/* node:coverage ignore next */')),
  pass('a node:coverage ignore next with a count', above('/* node:coverage ignore next 2 */')),
  pass('a node:coverage disable', above('/* node:coverage disable */')),
  pass('a node:coverage enable', above('/* node:coverage enable */')),
  fail('an ignore word no tool reads', above('/* istanbul ignore nextline */'), 'form'),
  fail('an upper-case istanbul', above('/* Istanbul ignore next */'), 'form'),
  fail('a node:coverage disable with a reason, which Node does not read', above('/* node:coverage disable: slow */'), 'form'),
  fail('a path in a coverage reason', above('/* c8 ignore next -- see src/a.ts */'), 'path'),
]);

verify('contract: DR 074 §3, a bundler, minifier or formatter annotation the tool honours is a tool directive', [
  pass('a pure annotation', 'export const first = /* #__PURE__ */ Object.freeze({});\n'),
  pass('an at-sign pure annotation', 'export const first = /*@__PURE__*/ Object.freeze({});\n'),
  pass('a no-side-effects annotation', '/* #__NO_SIDE_EFFECTS__ */\nexport function first() {}\n', { line: 1 }),
  pass('a webpack chunk name, whose value is the directive', "export const first = () => import(/* webpackChunkName: \"src/chunk\" */ './x.js');\n"),
  pass('two webpack magic comments', "export const first = () => import(/* webpackChunkName: \"x\", webpackPrefetch: true */ './x.js');\n"),
  pass('a webpack ignore', "export const first = () => import(/* webpackIgnore: true */ './x.js');\n"),
  pass('webpack exports', "export const first = () => import(/* webpackExports: [\"a\", \"b\"] */ './x.js');\n"),
  pass('a webpack include', "export const first = () => import(/* webpackInclude: /\\.json$/ */ './x.js');\n"),
  pass('a vite ignore', 'export const first = (name) => import(/* @vite-ignore */ name);\n'),
  pass('a prettier ignore line', above('// prettier-ignore')),
  pass('a prettier ignore block', above('/* prettier-ignore */')),
  pass('a ReSharper suppression', above('// ReSharper disable once UnusedVariable')),
  fail('a pure annotation without its sigil', 'export const first = /* __PURE__ */ Object.freeze({});\n', 'form', { line: 1 }),
  fail('webpack magic with prose', "export const first = () => import(/* webpackChunkName: \"x\" because it is big */ './x.js');\n", 'form', { line: 1 }),
  fail('a vite ignore with prose', 'export const first = (name) => import(/* @vite-ignore because */ name);\n', 'form', { line: 1 }),
  fail('a prettier ignore with prose', above('// prettier-ignore because'), 'form'),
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
