import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { describe, test } from 'node:test';
import { parser as tsParser, typescript as ts } from '../../../DynaDocs.Tests/coverage/ordering-tools.mjs';
import { lint } from './harness.mjs';

const fixtures = [
  {
    pragma: 'jsx',
    comment: '/** @jsx h -- Preact supplies the factory */',
    body: 'export const view = <div />;',
    runtime: 'classic',
    kept: /\bh\("div", null\)/u,
    dropped: /React\.createElement\("div", null\)/u,
  },
  {
    pragma: 'jsxFrag',
    comment: '/** @jsxFrag Fragment -- Preact supplies the fragment */',
    body: 'export const view = <></>;',
    runtime: 'classic',
    kept: /React\.createElement\(Fragment, null\)/u,
    dropped: /React\.createElement\(React\.Fragment, null\)/u,
  },
  {
    pragma: 'jsxImportSource',
    comment: '/** @jsxImportSource preact -- Preact supplies the runtime */',
    body: 'export const view = <div />;',
    runtime: 'automatic',
    kept: /from "preact\/jsx-runtime"/u,
    dropped: /from "react\/jsx-runtime"/u,
  },
  {
    pragma: 'jsxRuntime',
    comment: '/** @jsxRuntime classic -- the view renders with React.createElement */',
    body: 'export const view = <div />;',
    runtime: 'automatic',
    kept: /React\.createElement\("div", null\)/u,
    dropped: /from "react\/jsx-runtime"/u,
  },
];

const extensions = [['view.jsx', 'jsx'], ['view.tsx', 'tsx']];

const emitters = [['typescript', []], ['babel', ['jsx-pragma']], ['an undeclared emitter', ['jsx-pragma']]];

const declaration = (emitter, runtime) => {
  if (emitter === 'an undeclared emitter') {
    return 'error';
  }
  return ['error', emitter === 'typescript' ? { jsxEmitter: emitter, jsxRuntime: runtime } : { jsxEmitter: emitter }];
};

const verdict = (code, filename, emitter, runtime) => lint(code, filename,
  { files: ['**/*.tsx'], languageOptions: { parser: tsParser, parserOptions: { ecmaFeatures: { jsx: true } } } },
  { files: ['**/*.jsx'], languageOptions: { parserOptions: { ecmaFeatures: { jsx: true } } } },
  { files: ['**/*.jsx', '**/*.tsx'], rules: { 'dydo/comment-forms': declaration(emitter, runtime) } })
  .filter((message) => message.ruleId === 'dydo/comment-forms' || message.fatal)
  .map((message) => message.messageId ?? message.message);

const typescriptEmit = (source, fileName, runtime) => ts.transpileModule(source, {
  fileName,
  compilerOptions: {
    jsx: runtime === 'classic' ? ts.JsxEmit.React : ts.JsxEmit.ReactJSX,
    allowJs: true,
    module: ts.ModuleKind.ESNext,
    target: ts.ScriptTarget.ESNext,
  },
}).outputText;

describe('contract: DYD-2583, a leading reasoned JSX pragma passes only under the emitter the project declares to keep it', () => {
  for (const fixture of fixtures) {
    for (const [filename] of extensions) {
      const source = `${fixture.comment}\n${fixture.body}\n`;
      for (const [emitter, expected] of emitters) {
        test(`@${fixture.pragma} in ${filename} under ${emitter}, the ${fixture.runtime} runtime declared where it applies`, () => {
          assert.deepEqual(verdict(source, filename, emitter, fixture.runtime), expected);
        });
      }
      test(`@${fixture.pragma} in ${filename}: TypeScript emits with the pragma's value, and without the pragma it falls back`, () => {
        assert.match(typescriptEmit(source, filename, fixture.runtime), fixture.kept);
        assert.match(typescriptEmit(`${fixture.body}\n`, filename, fixture.runtime), fixture.dropped);
      });
    }
  }
});

const babel = (() => {
  try {
    const require = createRequire(import.meta.url);
    return {
      core: require('@babel/core'),
      jsx: require.resolve('@babel/plugin-transform-react-jsx'),
      typescript: require.resolve('@babel/plugin-transform-typescript'),
    };
  } catch {
    return null;
  }
})();

const babelEmit = (source, filename, runtime) => babel.core.transformSync(source, {
  filename,
  babelrc: false,
  configFile: false,
  plugins: [
    ...(filename.endsWith('.tsx') ? [[babel.typescript, { isTSX: true }]] : []),
    [babel.jsx, { runtime }],
  ],
}).code;

describe('contract: DYD-2583, Babel drops each reasoned JSX pragma, so it fails under babel', { skip: babel ? false : 'Babel and its JSX and TypeScript transforms are not installed here' }, () => {
  for (const fixture of fixtures) {
    for (const [filename] of extensions) {
      test(`@${fixture.pragma} in ${filename}: Babel emits the fallback despite the pragma`, () => {
        assert.match(babelEmit(`${fixture.comment}\n${fixture.body}\n`, filename, fixture.runtime), fixture.dropped);
      });
      test(`@${fixture.pragma} in ${filename}: Babel applies the same pragma bare`, () => {
        const bare = fixture.comment.replace(/ -- .*\*\/$/u, ' */');
        assert.match(babelEmit(`${bare}\n${fixture.body}\n`, filename, fixture.runtime), fixture.kept);
      });
    }
  }
});

test('contract: DYD-2583, jsxEmitter accepts only typescript or babel', () => {
  for (const jsxEmitter of ['typescript', 'babel']) {
    assert.deepEqual(lint('export const first = 0;\n', 'index.js', { rules: { 'dydo/comment-forms': ['error', { jsxEmitter }] } }), []);
  }
  assert.throws(() => lint('export const first = 0;\n', 'index.js', { rules: { 'dydo/comment-forms': ['error', { jsxEmitter: 'swc' }] } }),
    /Value "swc" should be equal to one of the allowed values/u);
  assert.throws(() => lint('export const first = 0;\n', 'index.js', { rules: { 'dydo/comment-forms': ['error', { emitter: 'typescript' }] } }),
    /additional properties|emitter/u);
});

test('contract: DYD-2583, an undeclared emitter names the option and why the pragma fails', () => {
  const [message] = lint('/** @jsx h -- Preact supplies the factory */\nexport const view = <div />;\n', 'view.jsx',
    { files: ['**/*.jsx'], languageOptions: { parserOptions: { ecmaFeatures: { jsx: true } } } });
  assert.equal(message.messageId, 'jsx-pragma');
  assert.match(message.message, /^This JSX pragma is no tool directive here: no jsxEmitter is set for this file/u);
  assert.match(message.message, /\(dydo DR 074\)\.$/u);
});
