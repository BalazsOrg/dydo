import assert from 'node:assert/strict';
import { join, sep } from 'node:path';
import { test } from 'node:test';
import { typescript as ts } from '../../../DynaDocs.Tests/coverage/ordering-tools.mjs';

const consumer = join(import.meta.dirname, 'consumer.mts').split(sep).join('/');

const problems = (source) => {
  const options = {
    strict: true,
    noEmit: true,
    types: [],
    target: ts.ScriptTarget.ES2022,
    module: ts.ModuleKind.NodeNext,
    moduleResolution: ts.ModuleResolutionKind.NodeNext,
  };
  const host = ts.createCompilerHost(options);
  const { fileExists, readFile } = host;
  host.fileExists = (file) => file === consumer || fileExists(file);
  host.readFile = (file) => (file === consumer ? source : readFile(file));
  return ts.getPreEmitDiagnostics(ts.createProgram([consumer], options, host))
    .map(({ code }) => code);
};

test('trap: DYD-4884, the types take any string as a rule name and still know the rules by name', () => {
  assert.deepEqual(problems(`import dydo from 'eslint-plugin-dydo';
    for (const key of Object.keys(dydo.rules)) dydo.rules[key].create({});
    for (const key of Object.keys(dydo.configs.recommended.rules)) dydo.configs.recommended.rules[key] satisfies 'error';
    dydo.rules['comment-forms'].meta;
    dydo.rules.stepdown.meta;
    dydo.configs.recommended.rules['dydo/comment-forms'] satisfies 'error';
    dydo.configs.typescript.rules['dydo/stepdown'] satisfies 'error';
    dydo.configs.typescript.files satisfies string[];`), []);
  assert.deepEqual(problems("import dydo from 'eslint-plugin-dydo';\ndydo.rules.stepdown satisfies string;"), [1360]);
});
