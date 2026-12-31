import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, readFileSync, realpathSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';

const plugin = join(import.meta.dirname, '..');
const root = join(plugin, '../..');
const tools = join(root, 'DynaDocs.Tests/coverage/node_modules');
const eslint = join(tools, 'eslint/bin/eslint.js');

const total = 'export function total(n: number) { return n + tax(n); }';
const tax = 'function tax(n: number) { return n / 5; }';
const fault = `${tax}\n${total}\n`;

const firstWholeConfig = (page) => {
  const example = readFileSync(join(root, page), 'utf8').split('```js').slice(1)
    .map((block) => block.split('```')[0])
    .find((code) => code.includes('export default'));
  assert.ok(example, `${page} shows no config`);
  return example;
};

const project = (t, config, files) => {
  const folder = mkdtempSync(join(realpathSync(tmpdir()), 'dydo-config-'));
  t.after(() => rmSync(folder, { recursive: true, force: true }));
  mkdirSync(join(folder, 'node_modules/@typescript-eslint'), { recursive: true });
  symlinkSync(plugin, join(folder, 'node_modules/eslint-plugin-dydo'), 'junction');
  // QUIRK(Node on Windows): with @typescript-eslint itself linked it did not find the parser, which pnpm links too; a link to the parser's real folder worked.
  symlinkSync(realpathSync(join(tools, '@typescript-eslint/parser')), join(folder, 'node_modules/@typescript-eslint/parser'), 'junction');
  for (const [name, text] of Object.entries({ 'package.json': '{"private":true,"type":"module"}', 'eslint.config.js': config, ...files }))
    writeFileSync(join(folder, name), text);
  return {
    read: (name) => readFileSync(join(folder, name), 'utf8'),
    eslint: (...args) => {
      const done = spawnSync(process.execPath, [eslint, '.', ...args], { cwd: folder, encoding: 'utf8', timeout: 60000 });
      assert.ifError(done.error);
      return { status: done.status, said: done.stdout + done.stderr };
    },
  };
};

for (const page of ['lint/eslint-plugin-dydo/README.md', 'dydo/reference/stacks/typescript.md', 'Scaffold/dydo/reference/stacks/typescript.md']) {
  test(`trap: DYD-5123, a TypeScript project that copied the config was told nothing, and none of its files was read | the example of ${page} finds a fault in each kind of file`, (t) => {
    const names = ['price.ts', 'page.tsx', 'module.mts', 'common.cts'];
    const { eslint: run, read } = project(t, firstWholeConfig(page),
      { ...Object.fromEntries(names.map((name) => [name, fault])), 'plain.js': fault.replaceAll(': number', '') });

    const { status, said } = run();

    assert.equal(status, 1, said);
    for (const name of [...names, 'plain.js']) assert.match(said, new RegExp(name.replace('.', '\\.'), 'u'));
    assert.equal(said.match(/dydo\/stepdown/gu)?.length, 10, said);
    assert.deepEqual(run('--fix'), { status: 0, said: '' });
    assert.equal(read('price.ts'), `${total}\n${tax}\n`);
  });
}

test('contract: README.md, the typescript config names the files itself | without a parser ESLint says that it cannot read them', (t) => {
  const { status, said } = project(t, 'import dydo from "eslint-plugin-dydo";\nexport default [dydo.configs.typescript];\n', { 'price.ts': fault }).eslint();
  assert.equal(status, 1);
  assert.match(said, /price\.ts[\s\S]*Parsing error/u);
});

test('edge: DYD-5123, recommended alone stays as it was for the projects that use it | it adds no file to those ESLint reads', (t) => {
  assert.deepEqual(project(t, 'import dydo from "eslint-plugin-dydo";\nexport default [dydo.configs.recommended];\n', { 'price.ts': fault }).eslint(),
    { status: 0, said: '' });
});
