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

test('dyd-2481: a path as a nested option key of an inline config fails, read with inline config off', () => {
  assert.deepEqual(reports(above('/* eslint no-restricted-imports: [2, {src/app: true}] */')), [['path', 2]]);
});

test('a global setting ESLint does not read, holding a path, fails, read with inline config off', () => {
  assert.deepEqual(reports(above('/* global now:src/app */')), [['path', 2]]);
});

test('dyd-2481: an element named __proto__ is no triple-slash directive and does not crash the rule', () => {
  assert.deepEqual(reports(leading('/// <__proto__ />')), [['form', 1]]);
  assert.deepEqual(reports(leading('/// <constructor path="x" />')), [['form', 1]]);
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
  pass('a disable of a scoped plugin rule without a reason', above('// eslint-disable-next-line @typescript-eslint/no-explicit-any')),
  pass('a disable of several rules, one with a time word', above('/* eslint-disable no-new, @typescript-eslint/no-explicit-any,@typescript-eslint/ban-ts-comment */')),
  pass('an inline config of a plugin rule with options', above('/* eslint @typescript-eslint/no-explicit-any: ["error", { "fixToUnknown": true }] */')),
  pass('a global whose name is a time word', above('/* global now: readonly, window */')),
  pass('dyd-2484: a global list separated by whitespace', above('/* global debug now:readonly */')),
  pass('a global list with each setting ESLint reads', above('/* globals a:writable, b: off c:true,d:false e : readonly */')),
  pass('dyd-2484: an inline config without commas', above('/* eslint no-undef: 0 no-new: 0 */')),
  pass('an inline config without commas after an options array', above('/* eslint no-new: [0] no-undef: "off" */')),
  fail('a time word in an option value of an inline config without commas', above('/* eslint no-undef: 0 no-restricted-syntax: [2, "new"] */'), 'time-word'),
  fail('dyd-2476: a file name in an exported list', above('/* exported Example, src/a.ts */'), 'path'),
  fail('dyd-2476: a path in an inline config option', above('/* eslint no-restricted-imports: ["error", "src/app"] */'), 'path'),
  pass('dyd-2479: a disable of a registered dotted rule', above('/* eslint-disable import/extensions.js */')),
  pass('dyd-2481: a disable of a quoted dotted rule', above('/* eslint-disable "import/extensions.js" */')),
  pass('dyd-2481: an inline config of a quoted dotted rule', above('/* eslint "import/extensions.js": off */')),
  pass('an inline config of a registered dotted rule', above('/* eslint import/extensions.js: off */')),
  fail('dyd-2479: an unquoted path in an inline config option', above('/* eslint no-restricted-imports: [2, src/app , "vendor"] */'), 'path'),
  pass('dyd-2486: an escaped double quote in an option string before a no-new override', above('/* eslint no-restricted-syntax: [2, "Literal[value=\'\\"\']"], no-new: 0 -- the selector bans a quoted literal */')),
  pass('an escaped single quote in an option string before a no-new override', above("/* eslint no-restricted-syntax: [2, 'Literal[value=\"it\\'s\"]'], no-new: 0 -- the selector bans an apostrophe */")),
  pass('an escaped backslash before the closing quote of an option string', above('/* eslint no-restricted-syntax: [2, "a\\\\"], no-new: 0 -- the selector bans a backslash */')),
  pass('an escaped backslash before an escaped quote in an option string', above('/* eslint no-restricted-syntax: [2, "a\\\\\\"b"], no-new: 0 -- the selector bans a backslash */')),
  fail('a path in an option string after an escaped double quote', above('/* eslint no-restricted-syntax: [2, "a\\"b src/app"], no-undef: 0 -- the selector bans a quoted literal */'), 'path'),
  fail('a path in an option string after an escaped single quote', above("/* eslint no-restricted-syntax: [2, 'a\\'b src/app'], no-undef: 0 -- the selector bans a quoted literal */"), 'path'),
  fail('a time word in an option string after an escaped double quote', above('/* eslint no-restricted-syntax: [2, "a\\"b the new one"], no-undef: 0 -- the selector bans a quoted literal */'), 'time-word'),
  fail('a hash in an option string after an escaped backslash', above('/* eslint no-restricted-syntax: [2, "a\\\\", "since ab05c7f"], no-undef: 0 -- the selector bans a backslash */'), 'hash'),
  fail('a path after an option string that ends in an escaped backslash', above('/* eslint no-restricted-syntax: [2, "a\\\\", src/app], no-undef: 0 -- the selector bans a backslash */'), 'path'),
  fail('dyd-2476: a path in a global list', above('/* global ./src/app */'), 'path'),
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
  pass('a reference to scoped types', leading('/// <reference types="@types/node" resolution-mode="require" />')),
  pass('a reference to a lib', leading('/// <reference lib="es2015.promise" />')),
  pass('a no-default-lib reference', leading('/// <reference no-default-lib="true"/>')),
  fail('dyd-2472: a reference to a path, whose path the content bans read', leading('/// <reference path="./globals.d.ts" />'), 'path', { line: 1 }),
  fail('dyd-2472: a bare reference, which only espree parses', leading('/// <reference />'), 'form', { line: 1, parsers: ['js'] }),
  fail('a reference with an attribute TypeScript does not read, which only espree parses', leading('/// <reference src="x" />'), 'form', { line: 1, parsers: ['js'] }),
  fail('dyd-2479: a no-default-lib reference that is not true, which only espree parses', leading('/// <reference no-default-lib="false" />'), 'form', { line: 1, parsers: ['js'] }),
  fail('dyd-2479: a reference to types by a relative path', leading('/// <reference types="./src/types" />'), 'path', { line: 1 }),
  fail('dyd-2479: an extra reference attribute TypeScript does not define', leading('/// <reference types="node" memo="src/app" />'), 'form', { line: 1 }),
  fail('dyd-2481: a name attribute on a reference', leading('/// <reference types="node" name="src/app" />'), 'form', { line: 1 }),
  pass('a reference to types with a resolution mode', leading('/// <reference types="node" resolution-mode="import" />')),
  pass('an amd-module with its name', leading('/// <amd-module name="fixture" />')),
  pass('an amd-module with a slashed module name', leading('/// <amd-module name="vendor/fixture" />')),
  pass('an amd-dependency with its path', leading("/// <amd-dependency path='legacy' />")),
  fail('an amd-dependency with a path the content bans read', leading("/// <amd-dependency path='./src/legacy' />"), 'path', { line: 1 }),
  pass('a jsx pragma in a doc comment', leading('/** @jsx h */')),
  pass('dyd-2308: an upper-case jsxRuntime, which TypeScript lower-cases', leading('/* @JSXRUNTIME classic */')),
  pass('a jsxImportSource pragma', leading('/** @jsxImportSource preact */')),
  pass('a scoped jsxImportSource pragma', leading('/** @jsxImportSource @emotion/react */')),
  pass('a dotted jsx factory', leading('/** @jsx React.createElement */')),
  fail('dyd-2476: a relative jsxImportSource, whose path the content bans read', leading('/** @jsxImportSource ./src/jsx */'), 'path', { line: 1 }),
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
  pass('a scoped jsxImportSource in a line comment', above('// @jsxImportSource @emotion/react')),
  fail('dyd-2476: a relative jsxImportSource in a line comment', above('// @jsxImportSource ./src/jsx'), 'path'),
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
  pass('a webpack chunk name', "export const first = () => import(/* webpackChunkName: \"vendor-[request]\" */ './x.js');\n"),
  fail('dyd-2476: a webpack chunk name, whose value the content bans read', "export const first = () => import(/* webpackChunkName: \"src/chunk\" */ './x.js');\n", 'path', { line: 1 }),
  pass('two webpack magic comments', "export const first = () => import(/* webpackChunkName: \"x\", webpackPrefetch: true */ './x.js');\n"),
  pass('a webpack ignore', "export const first = () => import(/* webpackIgnore: true */ './x.js');\n"),
  pass('webpack exports', "export const first = () => import(/* webpackExports: [\"a\", \"b\"] */ './x.js');\n"),
  pass('a webpack include', "export const first = () => import(/* webpackInclude: /\\.json$/ */ './x.js');\n"),
  pass('a webpack exclude whose pattern holds a slash', "export const first = () => import(/* webpackExclude: /locale\\/en\\.json$/ */ './x.js');\n"),
  pass('a webpack mode', "export const first = () => import(/* webpackMode: \"lazy-once\" */ './x.js');\n"),
  pass('a webpack preload', "export const first = () => import(/* webpackPreload: true */ './x.js');\n"),
  pass('a webpack fetch priority', "export const first = () => import(/* webpackFetchPriority: \"high\" */ './x.js');\n"),
  fail('dyd-2472: a webpack magic comment webpack does not know', "export const first = () => import(/* webpackBanana: true */ './x.js');\n", 'form', { line: 1 }),
  fail('a known and an unknown webpack magic comment', "export const first = () => import(/* webpackMode: \"lazy\", webpackBanana: true */ './x.js');\n", 'form', { line: 1 }),
  pass('dyd-2472: a source map URL', above('//# sourceMappingURL=https://example.org/maps/api')),
  pass('a relative source map URL', '//# sourceMappingURL=index.js.map\n', { line: 1 }),
  pass('a legacy source map URL', '//@ sourceMappingURL=index.js.map\n', { line: 1 }),
  pass('a source URL', above('//# sourceURL=webpack://app/src/a.js')),
  pass('a source map URL in a block comment', '/*# sourceMappingURL=index.js.map */\n', { line: 1 }),
  fail('dyd-2479: a webpack mode given a regex, which webpack ignores', "export const first = () => import(/* webpackMode: /src\\/app/ */ './x.js');\n", 'form', { line: 1 }),
  fail('dyd-2481: a webpack mode given a character-class regex', "export const first = () => import(/* webpackMode: /[ab]/ */ './x.js');\n", 'form', { line: 1 }),
  fail('a webpack include given a string, which webpack ignores', "export const first = () => import(/* webpackInclude: \"src/app\" */ './x.js');\n", 'form', { line: 1 }),
  pass('dyd-2479: a source map URL with no space', '//#sourceMappingURL=index.js.map\n'),
  pass('dyd-2479: a source map URL after a no-break space', '//# sourceMappingURL=index.js.map\n'),
  pass('a source map URL with trailing whitespace', '//# sourceMappingURL=index.js.map \n'),
  fail('a source map URL with prose after it', above('//# sourceMappingURL=index.js.map for the debugger'), 'form'),
  fail('a source map URL after a space', above('// # sourceMappingURL=index.js.map'), 'form'),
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
