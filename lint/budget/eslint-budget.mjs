import { spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { createRequire } from 'node:module';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { pathToFileURL } from 'node:url';
import { parseArgs } from 'node:util';
import { timingRun, timingTable } from './eslint-timing.mjs';
import { report, verdict } from './verdict.mjs';

const dydoFixture = [
  'npm/**/*.{js,cjs}',
  'setup-skills.mjs',
  'statechart/**/*.mjs',
  'claims/**/*.mjs',
  'tools/**/*.{js,mjs}',
  'skills/**/*.{js,mjs,cjs}',
  'DynaDocs.Tests/coverage/**/*.cjs',
];

const pluginEslint = () => {
  const require = createRequire(resolve(import.meta.dirname, '../eslint-plugin-dydo/package.json'));
  return join(dirname(require.resolve('eslint/package.json')), 'bin/eslint.js');
};

const { values, positionals } = parseArgs({
  allowPositionals: true,
  options: {
    root: { type: 'string', default: resolve(import.meta.dirname, '../..') },
    config: { type: 'string', default: resolve(import.meta.dirname, 'eslint.config.mjs') },
    eslint: { type: 'string' },
    baseline: { type: 'string', default: 'core' },
    runs: { type: 'string', default: '11' },
  },
});

const root = resolve(values.root);
const config = resolve(values.config);
const eslint = values.eslint ? resolve(values.eslint) : pluginEslint();
const files = positionals.length > 0 ? positionals : dydoFixture;
const runs = Number(values.runs);
const settings = await import(pathToFileURL(resolve(import.meta.dirname, 'eslint.config.mjs')).href);
const baseline = values.baseline === 'core' ? settings.coreRules : undefined;
const out = mkdtempSync(join(tmpdir(), 'dydo-eslint-budget-'));

const lint = (run) => {
  const results = join(out, `${run}.json`);
  const result = spawnSync(process.execPath, [eslint, '--config', config, '--concurrency', 'off', '--format', 'json', '--output-file', results, ...files], {
    cwd: root,
    encoding: 'utf8',
    env: { ...process.env, TIMING: 'all' },
    maxBuffer: 1 << 28,
  });
  if (result.status !== 0 && result.status !== 1) {
    throw new Error(`ESLint failed (exit ${result.status})\n${result.stdout}\n${result.stderr}`);
  }
  const linted = JSON.parse(readFileSync(results, 'utf8'));
  const fatal = linted.flatMap((file) => file.messages.filter((message) => message.fatal).map((message) => `${file.filePath}: ${message.message}`));
  if (linted.length === 0 || fatal.length > 0) {
    throw new Error(linted.length === 0 ? 'ESLint linted no file' : `ESLint could not parse:\n${fatal.join('\n')}`);
  }
  return { times: timingTable(result.stdout), files: linted.length };
};

try {
  const measured = [];
  for (let run = 1; run <= runs; run++) {
    const { times, files: count } = lint(run);
    const result = timingRun(times, { rule: settings.rule, baseline });
    console.log(`run ${run}: ${count} files; ${settings.rule} ${result.rule.toFixed(3)} ms; baseline ${JSON.stringify(result.baseline)}`);
    measured.push(result);
  }
  const result = verdict(measured);
  const against = baseline ? `the median of ${baseline.length} core rules` : 'the median rule of the TIMING table';
  console.log(report(`${settings.rule} against ${against}, ${runs} runs`, 'ms', result));
  process.exitCode = result.withinBudget ? 0 : 1;
} catch (error) {
  console.error(error.message);
  process.exitCode = 2;
} finally {
  rmSync(out, { recursive: true, force: true });
}
