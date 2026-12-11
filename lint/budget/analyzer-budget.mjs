import { spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { parseArgs } from 'node:util';
import { enabledRuleIds } from './analyzer-config.mjs';
import { budgetRun } from './analyzer-report.mjs';
import { report, verdict } from './verdict.mjs';

const dydoProjects = [
  'DynaDocs.csproj',
  'DynaDocs.Tests/DynaDocs.Tests.csproj',
  'lint/Dydo.Analyzers.Tests/Dydo.Analyzers.Tests.csproj',
  'DynaDocs.Tests/coverage/metrics/GateMetrics.csproj',
];

const { values } = parseArgs({
  options: {
    root: { type: 'string', default: resolve(import.meta.dirname, '../..') },
    project: { type: 'string', multiple: true },
    runs: { type: 'string', default: '5' },
    out: { type: 'string' },
  },
});

const root = resolve(values.root);
const projects = values.project ?? dydoProjects;
const runs = Number(values.runs);
const out = values.out ? resolve(values.out) : mkdtempSync(join(tmpdir(), 'dydo-analyzer-budget-'));
const ruleset = resolve(import.meta.dirname, 'dyda001-warning.ruleset');

const dotnet = (args, label) => {
  const result = spawnSync('dotnet', args, { cwd: root, encoding: 'utf8', maxBuffer: 1 << 30 });
  if (result.status !== 0) {
    process.stderr.write(`${result.stdout}\n${result.stderr}\n${label} failed (exit ${result.status}); logs in ${out}\n`);
    process.exit(2);
  }
};

const shared = [
  '-nodeReuse:false',
  '-p:UseSharedCompilation=false',
  '-p:DydoCommentFenceLifted=true',
  `-p:CodeAnalysisRuleSet=${ruleset}`,
  '-p:WarningsNotAsErrors=DYDA001',
];

for (const project of projects) {
  dotnet(['build', project, ...shared, '-v:q'], `preparing ${project}`);
}

const measured = [];
for (let run = 1; run <= runs; run++) {
  const builds = projects.map((project, index) => {
    const name = `${run}-${index}`;
    const log = join(out, `${name}.log`);
    const sarif = join(out, `${name}.sarif`);
    dotnet([
      'build', project, ...shared, '--no-incremental', '-v:q',
      '-p:BuildProjectReferences=false',
      '-p:ReportAnalyzer=true',
      `-p:ErrorLog=${sarif}%2Cversion=2.1`,
      `-flp:LogFile=${log};Verbosity=detailed`,
    ], `run ${run}, ${project}`);
    const text = readFileSync(log, 'utf8');
    const enabled = enabledRuleIds(text, JSON.parse(readFileSync(sarif, 'utf8')), dirname(resolve(root, project)), (path) => readFileSync(path, 'utf8'));
    return { log: text, enabled };
  });
  try {
    const result = budgetRun(builds, { rule: 'DYDA001', family: 'StyleCop.Analyzers.' });
    console.log(`run ${run}: DYDA001 ${result.rule.toFixed(3)} s; enabled StyleCop analyzers ${JSON.stringify(result.baseline)}`);
    measured.push(result);
  } catch (error) {
    console.error(`run ${run}: ${error.message}; logs in ${out}`);
    process.exit(2);
  }
}

const result = verdict(measured);
console.log(report(`DYDA001 against the median enabled StyleCop analyzer, ${projects.length} projects, ${runs} runs`, 's', result));
if (!values.out) {
  rmSync(out, { recursive: true, force: true });
}
process.exitCode = result.withinBudget ? 0 : 1;
