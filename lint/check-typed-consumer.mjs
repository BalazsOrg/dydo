// DYD-3011: node lint/check-typed-consumer.mjs <clean consumer directory>
// Install the packed plugin, ESLint, Perfectionist, the TS parser, TypeScript and @types/node there first.
import assert from 'node:assert/strict';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { join, resolve } from 'node:path';

const consumer = resolve(process.argv[2]);
const ts = createRequire(join(consumer, 'package.json'))('typescript');
const record = readFileSync(new URL('../dydo/reference/stacks/typescript.md', import.meta.url), 'utf8');
const examples = record.split('```js').map(block => block.split('```')[0].trim())
  .filter(code => code.includes('export default'));
for (const part of ['dydo.configs.typescript', 'guardClassOrder('])
  assert.ok(examples.some(code => code.includes('dydo.configs.recommended') && code.includes(part)), `Missing the ESLint config with ${part} in the TS stack`);

// Keep the public imports and check the whole examples against ESLint's flat config type.
const files = examples.map((example) => {
  const file = join(mkdtempSync(join(consumer, 'strict-')), 'eslint.config.mts');
  writeFileSync(file, example.replace(/;$/, '') + ' satisfies import("eslint").Linter.Config[];\n');
  return file;
});
const program = ts.createProgram(files, {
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
