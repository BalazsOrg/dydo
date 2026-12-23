// DYD-3011: node lint/check-typed-consumer.mjs <clean consumer directory>
// Install the packed plugin, ESLint, Perfectionist, the TS parser, TypeScript and @types/node there first.
import assert from 'node:assert/strict';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join, resolve } from 'node:path';

const consumer = resolve(process.argv[2]);
const ts = createRequire(join(consumer, 'package.json'))('typescript');
const record = readFileSync(new URL('../dydo/reference/stacks/typescript.md', import.meta.url), 'utf8');
const example = record.split('```js').map(block => block.split('```')[0].trim())
  .find(code => code.includes('guardClassOrder('));
assert.ok(example?.includes('dydo.configs.recommended'), 'Missing guarded ESLint config in the TS stack');

// Keep the public imports and check the whole example against ESLint's flat config type.
const file = join(mkdtempSync(join(consumer, 'strict-')), 'eslint.config.mts');
writeFileSync(file, example.replace(/;$/, '') + ' satisfies import("eslint").Linter.Config[];\n');
const program = ts.createProgram([file], {
  strict: true,
  noEmit: true,
  target: ts.ScriptTarget.ES2022,
  module: ts.ModuleKind.NodeNext,
  moduleResolution: ts.ModuleResolutionKind.NodeNext,
});
const diagnostics = ts.getPreEmitDiagnostics(program);
if (diagnostics.length) {
  console.error(ts.formatDiagnostics(diagnostics, {
    getCanonicalFileName: name => name,
    getCurrentDirectory: () => consumer,
    getNewLine: () => '\n',
  }));
  process.exitCode = 1;
}
