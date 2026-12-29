import assert from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { test } from 'node:test';
import { Linter, parser as tsParser } from '../../../DynaDocs.Tests/coverage/ordering-tools.mjs';
import dydo from '../index.mjs';

const rule = 'dydo/comment-forms';

const references = [
  'no-unused-vars',
  'no-redeclare',
  'no-shadow',
  'prefer-const',
  'no-use-before-define',
  'no-unreachable',
  'consistent-return',
  'array-callback-return',
  'no-fallthrough',
  'curly',
  'no-unexpected-multiline',
  'no-useless-escape',
];

const ceiling = 2;
const warmups = 3;
const runs = 15;

const pluginRoot = join(import.meta.dirname, '..');
const fixtureRoot = join(import.meta.dirname, 'speed', 'fixture');

const fixture = readdirSync(fixtureRoot, { recursive: true })
  .filter((name) => name.endsWith('.txt'))
  .sort()
  .map((name) => ({ filename: join(fixtureRoot, name.slice(0, -'.txt'.length)), code: readFileSync(join(fixtureRoot, name), 'utf8') }));

const rules = Object.fromEntries([rule, ...references].map((name) => [name, 'error']));

const config = [
  {
    files: ['**/*.js', '**/*.mjs'],
    plugins: { dydo },
    languageOptions: { ecmaVersion: 'latest', sourceType: 'module' },
    rules,
  },
  {
    files: ['**/*.ts', '**/*.tsx'],
    plugins: { dydo },
    languageOptions: { ecmaVersion: 'latest', sourceType: 'module', parser: tsParser, parserOptions: { ecmaFeatures: { jsx: true } } },
    rules,
  },
];

const median = (values) => {
  const sorted = [...values].sort((a, b) => a - b);
  const middle = Math.floor(sorted.length / 2);
  return sorted.length % 2 === 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
};

const lintFixture = () => {
  const linter = new Linter({ cwd: pluginRoot });
  const times = Object.fromEntries([rule, ...references].map((name) => [name, 0]));
  for (const { filename, code } of fixture) {
    const { messages } = linter.verifyAndFix(code, config, { filename, fix: false, stats: true });
    assert.deepEqual(messages.filter((message) => message.fatal || message.ruleId === rule), [], filename);
    const [pass] = linter.getTimes().passes;
    for (const name of Object.keys(times)) {
      times[name] += pass.rules?.[name]?.total ?? 0;
    }
  }
  return times;
};

const ratioOf = (times) => times[rule] / median(references.map((name) => times[name]));

test(`contract: DYD-1609 acceptance 8, ${rule} costs at most ${ceiling}x the median core reference rule on a fixture that passes it`, (t) => {
  assert.ok(fixture.length > 0, 'the fixture holds no file');
  for (let run = 0; run < warmups; run++) {
    lintFixture();
  }
  const ratios = Array.from({ length: runs }, () => ratioOf(lintFixture()));
  const verdict = median(ratios);
  t.diagnostic(`${rule} over the median reference rule, ${runs} runs: median ${verdict.toFixed(3)}; ${ratios.map((ratio) => ratio.toFixed(3)).join(' ')}`);
  assert.ok(verdict <= ceiling, `${rule} costs ${verdict.toFixed(3)}x the median reference rule, above ${ceiling}x; ratios ${ratios.map((ratio) => ratio.toFixed(3)).join(' ')}`);
});
