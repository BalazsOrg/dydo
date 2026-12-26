import assert from 'node:assert/strict';
import { describe, test } from 'node:test';
import { parser as tsParser, typescript as ts } from '../../../DynaDocs.Tests/coverage/ordering-tools.mjs';
import { lint } from './harness.mjs';

const modes = [
  ['react', ts.JsxEmit.React, 'classic'],
  ['react-jsx', ts.JsxEmit.ReactJSX, 'automatic'],
  ['react-jsxdev', ts.JsxEmit.ReactJSXDev, 'automatic'],
];

const pragma = {
  jsx: ['/** @jsx h -- Preact supplies the factory */', (output) => /\bh\("div"/u.test(output)],
  jsxFrag: ['/** @jsxFrag F -- Preact supplies the fragment */', (output) => /\(F, /u.test(output)],
  jsxImportSource: ['/** @jsxImportSource preact -- Preact supplies the runtime */', (output) => /"preact\/jsx-(?:dev-)?runtime"/u.test(output)],
  classic: ['/** @jsxRuntime classic -- the view renders with createElement */', (output) => !/jsx-(?:dev-)?runtime/u.test(output)],
  automatic: ['/** @jsxRuntime automatic -- the view renders with the JSX runtime */', (output) => /jsx-(?:dev-)?runtime/u.test(output)],
  upperClassic: ['/** @jsxRuntime CLASSIC -- the view renders with createElement */', () => false],
  otherJsx: ['/** @jsx create -- Preact supplies the factory */', () => false],
  otherSource: ['/** @jsxImportSource solid-js -- Solid supplies the runtime */', () => false],
  noJsxArgument: ['/** @jsx -- Preact supplies the factory */', () => false],
  noRuntimeArgument: ['/** @jsxRuntime -- the view renders with createElement */', () => false],
};

const cases = [
  ['@jsx alone', ['jsx']],
  ['@jsxFrag alone', ['jsxFrag']],
  ['@jsx and @jsxFrag', ['jsx', 'jsxFrag']],
  ['@jsxImportSource alone', ['jsxImportSource']],
  ['@jsxRuntime classic alone', ['classic']],
  ['@jsxRuntime automatic alone', ['automatic']],
  ['@jsxRuntime classic before @jsx', ['classic', 'jsx']],
  ['@jsxRuntime automatic before @jsx', ['automatic', 'jsx']],
  ['@jsxRuntime classic before @jsxImportSource', ['classic', 'jsxImportSource']],
  ['@jsxImportSource before @jsx', ['jsxImportSource', 'jsx']],
  ['@jsxRuntime CLASSIC before @jsx', ['upperClassic', 'jsx']],
  ['@jsx with no argument', ['noJsxArgument']],
  ['@jsxRuntime with no argument', ['noRuntimeArgument']],
];

const body = 'export const view = <><div /></>;';

const emit = (source, fileName, jsx) => ts.transpileModule(source, {
  fileName,
  compilerOptions: { jsx, allowJs: true, module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ESNext },
}).outputText;

const verdicts = (source, fileName, options) => {
  const messages = lint(source, fileName,
    { files: ['**/*.tsx'], languageOptions: { parser: tsParser, parserOptions: { ecmaFeatures: { jsx: true } } } },
    { files: ['**/*.jsx'], languageOptions: { parserOptions: { ecmaFeatures: { jsx: true } } } },
    { files: ['**/*.jsx', '**/*.tsx'], rules: { 'dydo/comment-forms': ['error', options] } });
  assert.deepEqual(messages.filter((message) => message.ruleId !== 'dydo/comment-forms'), []);
  return (line) => messages.filter((message) => message.line === line).map((message) => message.messageId);
};

describe('contract: DYD-2589, under jsxEmitter typescript a JSX pragma passes only where TypeScript applies it', () => {
  for (const [name, names] of cases) {
    const source = `${names.map((key) => pragma[key][0]).join('\n')}\n${body}\n`;
    for (const fileName of ['view.jsx', 'view.tsx']) {
      for (const [mode, jsx, runtime] of modes) {
        test(`${name} in ${fileName}, emitted with jsx ${mode} and declared ${runtime}`, () => {
          const output = emit(source, fileName, jsx);
          const verdict = verdicts(source, fileName, { jsxEmitter: 'typescript', jsxRuntime: runtime });
          names.forEach((key, index) => {
            assert.equal(verdict(index + 1).length === 0, pragma[key][1](output), `${key} on line ${index + 1}: ${output}`);
          });
        });
      }
      test(`${name} in ${fileName} with no runtime declared passes a pragma only where every mode applies it`, () => {
        const verdict = verdicts(source, fileName, { jsxEmitter: 'typescript' });
        names.forEach((key, index) => {
          if (verdict(index + 1).length === 0) {
            for (const [mode, jsx] of modes) {
              assert.ok(pragma[key][1](emit(source, fileName, jsx)), `${key} passes, but jsx ${mode} ignores it`);
            }
          }
        });
      });
    }
  }
});

const repeated = [
  ['two runtimes, the last automatic', ['classic', 'automatic', 'jsx']],
  ['two runtimes, the last classic', ['automatic', 'classic', 'jsx']],
  ['two runtimes and an import source', ['classic', 'automatic', 'jsxImportSource']],
  ['two factories', ['classic', 'jsx', 'otherJsx']],
  ['two import sources', ['jsxImportSource', 'otherSource']],
  ['one factory twice', ['classic', 'jsx', 'jsx']],
];

test('contract: DYD-4885, a JSX pragma the file repeats fails, and so does each pragma a repeated @jsxRuntime decides', () => {
  const failing = { jsx: 'jsx', otherJsx: 'jsx', jsxImportSource: 'source', otherSource: 'source', classic: 'runtime', automatic: 'runtime' };
  for (const [name, names] of repeated) {
    const kinds = names.map((key) => failing[key]);
    const twice = (kind) => kinds.filter((other) => other === kind).length > 1;
    for (const fileName of ['view.jsx', 'view.tsx']) {
      for (const [, , runtime] of modes) {
        const verdict = verdicts(`${names.map((key) => pragma[key][0]).join('\n')}\n${body}\n`, fileName, { jsxEmitter: 'typescript', jsxRuntime: runtime });
        assert.deepEqual(names.map((_key, index) => verdict(index + 1)),
          kinds.map((kind) => (twice(kind) || twice('runtime') ? ['jsx-pragma'] : [])), `${name} in ${fileName}, declared ${runtime}`);
      }
    }
  }
});

const header = (comment) => `${comment}\n${body}\n`;

const ids = (comment, options, fileName = 'view.tsx') => verdicts(header(comment), fileName, options)(1);

test('contract: DYD-2589, @jsx and @jsxFrag fail under the automatic runtime and with no runtime declared, naming why', () => {
  const automatic = lint(header(pragma.jsx[0]), 'view.jsx',
    { files: ['**/*.jsx'], languageOptions: { parserOptions: { ecmaFeatures: { jsx: true } } } },
    { files: ['**/*.jsx'], rules: { 'dydo/comment-forms': ['error', { jsxEmitter: 'typescript', jsxRuntime: 'automatic' }] } });
  assert.equal(automatic[0].messageId, 'jsx-pragma');
  assert.match(automatic[0].message, /^This JSX pragma is no tool directive here: TypeScript ignores @jsx and @jsxFrag under the automatic JSX runtime/u);
  const undeclared = lint(header(pragma.jsxFrag[0]), 'view.jsx',
    { files: ['**/*.jsx'], languageOptions: { parserOptions: { ecmaFeatures: { jsx: true } } } },
    { files: ['**/*.jsx'], rules: { 'dydo/comment-forms': ['error', { jsxEmitter: 'typescript' }] } });
  assert.match(undeclared[0].message, /^This JSX pragma is no tool directive here: no jsxRuntime is set for this file/u);
  assert.deepEqual(ids(pragma.jsx[0], { jsxEmitter: 'typescript', jsxRuntime: 'classic' }), []);
});

test('contract: DYD-2589, @jsxRuntime takes only classic or automatic, and content bans read its real argument first', () => {
  const typescript = { jsxEmitter: 'typescript' };
  assert.deepEqual(ids('/** @jsxRuntime now -- React supplies the runtime */', typescript), ['time-word']);
  assert.deepEqual(ids('/** @jsxRuntime CLASSIC -- the view renders with createElement */', typescript), ['jsx-pragma']);
  assert.deepEqual(ids('/** @jsxRuntime modern -- React supplies the runtime */', typescript), ['jsx-pragma']);
  assert.deepEqual(ids('/** @jsxRuntime src/runtime -- React supplies the runtime */', typescript), ['path']);
  assert.deepEqual(ids('/** @jsxRuntime classic */', typescript), ['reason']);
  assert.deepEqual(ids('/** @jsxRuntime automatic -- the view renders with the JSX runtime */', typescript), []);
  assert.deepEqual(ids('/** @jsx h -- the new factory */', { jsxEmitter: 'typescript', jsxRuntime: 'automatic' }), ['time-word']);
  assert.deepEqual(ids('/** @jsx h */', { jsxEmitter: 'typescript', jsxRuntime: 'classic' }), ['reason']);
});

test('contract: DYD-2589, jsxRuntime is validated and stands only beside jsxEmitter typescript', () => {
  const rule = (options) => () => lint('export const first = 0;\n', 'index.js', { rules: { 'dydo/comment-forms': ['error', options] } });
  for (const jsxRuntime of ['classic', 'automatic']) {
    assert.deepEqual(rule({ jsxEmitter: 'typescript', jsxRuntime })(), []);
  }
  assert.throws(rule({ jsxEmitter: 'typescript', jsxRuntime: 'react-jsx' }), /should be equal to one of the allowed values/u);
  assert.throws(rule({ jsxRuntime: 'classic' }), /jsxEmitter/u);
  assert.throws(rule({ jsxEmitter: 'babel', jsxRuntime: 'classic' }), /should be equal to one of the allowed values/u);
});
