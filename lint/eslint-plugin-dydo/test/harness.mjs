import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { after, describe, it } from 'node:test';
import { Linter, parser as tsParser, RuleTester } from '../../../DynaDocs.Tests/coverage/ordering-tools.mjs';
import dydo from '../index.mjs';
import rule from '../rules/comment-forms.mjs';

RuleTester.describe = describe;
RuleTester.it = it;
RuleTester.itOnly = it.only;

const root = mkdtempSync(join(tmpdir(), 'eslint-plugin-dydo-'));
after(() => rmSync(root, { recursive: true, force: true }));

const manifests = {
  'package.json': {
    name: 'fixture',
    exports: {
      '.': './index.js',
      './ts': './index.ts',
      './jsx': './view.jsx',
      './tsx': './view.tsx',
      './mjs': './module.mjs',
      './cjs': './script.cjs',
      './conditional': {
        types: './types/index.d.ts',
        import: { node: './esm/node.mjs', default: './esm/index.mjs' },
        require: './cjs/index.cjs',
      },
      './fallback': ['./fallback.js'],
      './star/*': './star/*.js',
      './starred': './starred/*.js',
      './folder/': './folder/',
      './bare': 'bare.js',
      './hidden': null,
      './nested': './nested/index.js',
      './main-only': './main-only/index.js',
      './broken': './broken/index.js',
    },
  },
  'nested/package.json': { name: 'nested' },
  'main-only/package.json': { name: 'main-only', main: './index.js' },
  'broken/package.json': '{ "exports": ',
};

for (const [relative, manifest] of Object.entries(manifests)) {
  mkdirSync(dirname(join(root, relative)), { recursive: true });
  writeFileSync(join(root, relative), typeof manifest === 'string' ? manifest : JSON.stringify(manifest));
}

export const file = (relative) => join(root, relative);

export const lint = (code, relative, ...configs) =>
  new Linter({ cwd: root }).verify(code, [dydo.configs.recommended, ...configs], file(relative));

const languageOptions = { ecmaVersion: 'latest', sourceType: 'module', parserOptions: { ecmaFeatures: { jsx: true } } };

const named = { meta: { schema: false }, create: () => ({}) };

const plugins = {
  '@typescript-eslint': { rules: { 'ban-ts-comment': named, 'no-explicit-any': named } },
  import: { rules: { 'extensions.js': named } },
};

const testers = {
  js: { tester: new RuleTester({ plugins, languageOptions }), published: 'index.js' },
  ts: { tester: new RuleTester({ plugins, languageOptions: { ...languageOptions, parser: tsParser } }), published: 'index.ts' },
};

export const above = (comment) => `export const first = 0;\n${comment}\nexport class Example {}\n`;

export const leading = (comment) => `${comment}\nexport class Example {}\n`;

export const pass = (name, code, options = {}) => ({ name, code, expect: [], ...options });

export const fail = (name, code, messageIds, options = {}) => ({
  name,
  code,
  expect: (Array.isArray(messageIds) ? messageIds : [[messageIds, options.line ?? 2]])
    .map(([messageId, line]) => ({ messageId, line })),
  ...options,
});

const asTest = (testCase, parser) => {
  const named = typeof testCase.filename === 'object' ? testCase.filename[parser] : testCase.filename;
  const filename = file(named ?? testers[parser].published);
  const shape = { name: `${parser}: ${testCase.name}`, code: testCase.code, filename, ...(testCase.options ? { options: testCase.options } : {}) };
  return testCase.expect.length === 0 ? shape : { ...shape, errors: testCase.expect };
};

export const verify = (title, cases) => {
  for (const parser of Object.keys(testers)) {
    const tests = cases.filter((testCase) => (testCase.parsers ?? ['js', 'ts']).includes(parser)).map((testCase) => asTest(testCase, parser));
    testers[parser].tester.run(`${title} (${parser})`, rule, {
      valid: tests.filter((test) => !test.errors),
      invalid: tests.filter((test) => test.errors),
    });
  }
};
