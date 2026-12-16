'use strict';
const fs = require('node:fs');
const path = require('node:path');
const { fileURLToPath } = require('node:url');
const { spawnSync } = require('node:child_process');

const PENDING = '.pending';
// A suite wrapper's exit when its tests failed and it could not write its verdict record: the failed
// tests still reach the row on the process exit (DYD-2498). python_suite.py names the same code.
const UNRECORDED_FAILURE = 3;

function loadMetrics() {
  try {
    return require('./js_metrics.cjs');
  } catch (error) {
    throw new Error(`JavaScript coverage tool unavailable: ${error.message}`);
  }
}

function canonical(root, candidate) {
  const value = candidate.startsWith('file:') ? fileURLToPath(candidate) : candidate;
  return path.resolve(root, value).replaceAll('\\', '/').toLowerCase();
}

function canonicalRows(root, report) {
  const rows = new Map();
  for (const [key, value] of Object.entries(report)) {
    const identity = canonical(root, key);
    if (rows.has(identity) || canonical(root, value.path) !== identity) {
      throw new Error(`Missing or ambiguous c8 source identity: ${key}`);
    }
    rows.set(identity, value);
  }
  return rows;
}

function samePoint(left, right) {
  return left.line === right.line && left.column === right.column;
}

function rawFunctions(root, output, targets) {
  const allowed = new Set(targets.map(target => canonical(root, target)));
  const scripts = new Map();
  const tmp = path.join(output, 'tmp');
  for (const name of fs.readdirSync(tmp).filter(name => name.endsWith('.json')).sort()) {
    const data = JSON.parse(fs.readFileSync(path.join(tmp, name), 'utf8'));
    if (!Array.isArray(data.result)) throw new Error('Invalid native V8 coverage result');
    const seen = new Set();
    for (const script of data.result) {
      if (!script.url || !script.url.startsWith('file:')) continue;
      const identity = canonical(root, script.url);
      if (!allowed.has(identity)) continue;
      if (!Array.isArray(script.functions)) throw new Error('Invalid native V8 function inventory');
      if (seen.has(identity)) throw new Error(`Ambiguous native V8 source identity: ${script.url}`);
      seen.add(identity);
      const rows = scripts.get(identity) || [];
      rows.push(script.functions);
      scripts.set(identity, rows);
    }
  }
  return scripts;
}

function nativeCallableCount(inventories, metric, relative) {
  let count = 0;
  let found = false;
  for (const inventory of inventories) {
    const raw = inventory.filter(fn => Array.isArray(fn.ranges) && fn.ranges.length
      && fn.ranges[0].startOffset === metric.start && fn.ranges[0].endOffset === metric.end);
    if (raw.length > 1) throw new Error(`Ambiguous native V8 callable join: ${relative}:${metric.id}`);
    if (raw.length === 1) {
      const value = raw[0].ranges[0].count;
      if (!Number.isInteger(value) || value < 0) throw new Error('Invalid native V8 function counter');
      count += value;
      found = true;
    }
  }
  // V8 left the callable out of its output: it has no points, a note (DR 068 G1, DYD-2355).
  return found ? count : null;
}

function istanbulCallableCounts(coverage, metric, relative) {
  const functions = Object.entries(coverage.fnMap || {}).filter(([, fn]) => samePoint(fn.loc.start, { line: metric.line, column: metric.column })
    && samePoint(fn.loc.end, { line: metric.end_line, column: metric.end_column }));
  const branches = Object.entries(coverage.branchMap || {}).filter(([, branch]) => branch.locations?.length === 1
    && samePoint(branch.locations[0].start, { line: metric.line, column: metric.column })
    && samePoint(branch.locations[0].end, { line: metric.end_line, column: metric.end_column }));
  if (functions.length > 1 || branches.length > 1) throw new Error(`Ambiguous Istanbul callable join: ${relative}:${metric.id}`);
  return [functions.length ? coverage.f[functions[0][0]] : null,
    branches.length ? coverage.b[branches[0][0]][0] : null];
}

function validateIstanbulCounts(counts, nativeCount, relative, metric) {
  for (const value of counts.filter(value => value !== null)) {
    if (!Number.isInteger(value) || value < 0 || value !== nativeCount) {
      throw new Error(`Disagreeing Istanbul callable join: ${relative}:${metric.id}`);
    }
  }
}

function callableExecutionCount(relative, identity, coverage, native, metric) {
  if (coverage.all === true) {
    const functions = Object.entries(coverage.fnMap || {});
    if (functions.length !== 1 || functions[0][1].name !== '(empty-report)'
        || Object.values(coverage.f).some(value => value !== 0)) {
      throw new Error(`Invalid c8 --all zero-hit witness: ${relative}`);
    }
    return 0;
  }
  const nativeCount = nativeCallableCount(native.get(identity) || [], metric, relative);
  if (nativeCount === null) return null;
  validateIstanbulCounts(istanbulCallableCounts(coverage, metric, relative),
    nativeCount, relative, metric);
  return nativeCount;
}

function measuredCallable(relative, identity, coverage, native, metric) {
  const count = callableExecutionCount(relative, identity, coverage, native, metric);
  if (count === null) return { ...metric, covered: 0, total: 0, execution_count: null };
  return { ...metric, covered: Number(count > 0), total: 1, execution_count: count };
}

function join(root, output, targets, metrics = loadMetrics()) {
  const { analyze, moduleMetrics } = metrics;
  root = path.resolve(root); output = path.resolve(output);
  const report = JSON.parse(fs.readFileSync(path.join(output, 'coverage-final.json'), 'utf8'));
  const rows = canonicalRows(root, report);
  const native = rawFunctions(root, output, targets);
  const modules = [];
  const expected = new Set(targets.map(target => canonical(root, target)));
  if (expected.size !== targets.length || [...rows.keys()].some(identity => !expected.has(identity))) {
    throw new Error('c8 coverage names a source outside the target inventory');
  }
  for (const relative of targets) {
    const absolute = path.resolve(root, relative);
    const identity = canonical(root, absolute);
    const coverage = rows.get(identity);
    if (!coverage) {
      // c8 left the target out of its output: a note, not a failure (DR 068 G1, DYD-2355).
      modules.push({ path: relative.replaceAll('\\', '/'), language: 'javascript', executable: true,
        declarative: false, lines: {}, branches: {}, methods: [],
        unmeasured: 'c8 recorded no coverage for this module' });
      continue;
    }
    const source = fs.readFileSync(absolute, 'utf8');
    const kind = relative.endsWith('.mjs') ? 'module' : 'commonjs';
    const metrics = analyze(source, kind).methods;
    const methods = metrics.map(metric => measuredCallable(relative, identity, coverage, native, metric));
    const lines = {};
    for (const [key, span] of Object.entries(coverage.statementMap || {})) {
      const hits = coverage.s[key];
      if (!Number.isInteger(hits) || hits < 0) throw new Error('Invalid Istanbul statement counter');
      const line = String(span.start.line);
      lines[line] = Math.max(lines[line] || 0, hits);
    }
    const branches = {};
    for (const [key, branch] of Object.entries(coverage.branchMap || {})) {
      const hits = coverage.b[key];
      if (!Array.isArray(hits) || hits.length !== branch.locations.length) throw new Error('Invalid Istanbul branch inventory');
      hits.forEach((count, index) => {
        if (!Number.isInteger(count) || count < 0) throw new Error('Invalid Istanbul branch counter');
        branches[`${key}:${index}`] = count;
      });
    }
    // A module with callables but no measured line is executable and unmeasured, a note (DYD-2355).
    const executable = Object.keys(lines).length > 0 || methods.length > 0;
    modules.push({ path: relative.replaceAll('\\', '/'), language: 'javascript',
      executable, declarative: !executable, lines, branches, methods, module: moduleMetrics(source, kind) });
  }
  return { schema: 1, modules };
}

// Under c8, runs the test command and records its own exit at `verdict`, apart from c8's exit.
function suiteRun(verdict, command) {
  const result = spawnSync(command[0], command.slice(1), { stdio: 'inherit', env: process.env });
  if (result.error) throw result.error;
  const status = Number.isInteger(result.status) ? result.status : 130;
  try {
    fs.mkdirSync(path.dirname(verdict), { recursive: true });
    fs.writeFileSync(verdict, JSON.stringify({ exit: status }) + '\n');
  } catch (error) {
    console.error(`The suite verdict could not be recorded: ${error.message}`);
    return status === 0 || status === 130 ? status : UNRECORDED_FAILURE;
  }
  return status;
}

function recordedSuite(verdict) {
  try {
    const status = JSON.parse(fs.readFileSync(verdict, 'utf8')).exit;
    return Number.isInteger(status) ? status : null;
  } catch {
    return null;
  }
}

function campaign(root, output, targets, command) {
  root = path.resolve(root); output = path.resolve(output);
  if (fs.existsSync(output) || !targets.length || !command.length) throw new Error('Invalid JavaScript campaign inputs');
  for (const target of targets) {
    const absolute = path.resolve(root, target);
    if (!absolute.startsWith(root + path.sep) || !fs.statSync(absolute).isFile()) throw new Error(`Invalid JavaScript target: ${target}`);
  }
  const c8 = path.join(__dirname, 'node_modules', 'c8', 'bin', 'c8.js');
  if (!fs.existsSync(c8) || !fs.statSync(c8).isFile()) throw new Error(`c8 coverage tool unavailable: ${c8}`);
  const metrics = loadMetrics();
  const dumps = path.join(output, 'tmp');
  fs.mkdirSync(dumps, { recursive: true });
  // QUIRK(foreground-child 3.3.1): c8's runner starts a watchdog that writes a V8 dump nobody waits for (DYD-3258).
  const verdict = path.join(output, 'suite.json');
  const suiteArgv = [__filename, '--suite-run', verdict, ...command.map(item => item === '{node}' ? process.execPath : item)];
  const run = spawnSync(process.execPath, suiteArgv,
    { cwd: root, stdio: 'inherit', env: { ...process.env, NODE_V8_COVERAGE: dumps } });
  if (run.error) throw run.error;
  if (!Number.isInteger(run.status)) return 130;
  const argv = [c8, 'report', '--all', '--exclude-after-remap=false', '--reports-dir', output,
    '--temp-directory', dumps, '--reporter=json', '--reporter=lcov'];
  for (const target of targets) argv.push('--include', target.replaceAll('\\', '/'));
  const report = spawnSync(process.execPath, argv, { cwd: root, stdio: 'inherit', env: process.env });
  if (report.error) throw report.error;
  if (!Number.isInteger(report.status)) return 130;
  // The test command's own exit is the verdict; c8's exit says only whether its report was written (DYD-2355).
  const suite = recordedSuite(verdict);
  if (suite === null && run.status === UNRECORDED_FAILURE) return 1;
  if (suite === null) throw new Error(`The test command recorded no verdict; it exited ${run.status}`);
  if (suite !== 0) return suite === 130 ? 130 : 1;
  if (report.status !== 0) throw new Error(`c8 exited ${report.status} after the tests passed`);
  fs.writeFileSync(path.join(output, 'joined.json'), JSON.stringify(join(root, output, targets, metrics), null, 2) + '\n');
  return 0;
}

// TypeScript needs source-stable points for a platform union. Node strips types without moving
// positions; Istanbul supplies the same zero-hit denominator to the loader and union verifier.
function typescriptSource(source, filename) {
  const { stripTypeScriptTypes } = require('node:module');
  const { createInstrumenter } = require('istanbul-lib-instrument');
  const { parse } = require('@typescript-eslint/parser');
  const instrumenter = createInstrumenter({ esModules: true, compact: false,
    preserveComments: false, coverageVariable: '__dydo_ts_coverage__' });
  // Ignore pragmas are never a coverage exemption (the static gate also reports them).
  let stripped = stripTypeScriptTypes(source, { mode: 'strip' });
  const { comments } = parse(stripped, { sourceType: 'module', comment: true, range: true });
  for (const { range: [start, end] } of comments.reverse()) {
    const comment = stripped.slice(start, end).replace(/(?:istanbul|c8|v8)(?=\s+ignore\b)/g,
      value => ' '.repeat(value.length));
    stripped = stripped.slice(0, start) + comment + stripped.slice(end);
  }
  const code = instrumenter.instrumentSync(stripped, filename);
  return { code, coverage: instrumenter.lastFileCoverage() };
}

function typescriptDenominator(root, targets) {
  const rows = {};
  for (const relative of targets) {
    const filename = path.resolve(root, relative);
    rows[relative] = typescriptSource(fs.readFileSync(filename, 'utf8').replaceAll('\r\n', '\n'), filename).coverage;
  }
  return rows;
}

function typescriptHook() {
  const { registerHooks } = require('node:module');
  const { randomUUID } = require('node:crypto');
  const { threadId } = require('node:worker_threads');
  const config = JSON.parse(fs.readFileSync(process.env.DYDO_TYPESCRIPT_COVERAGE, 'utf8'));
  const prepared = new Map(Object.entries(config.prepared));
  registerHooks({ load(url, context, nextLoad) {
    const code = url.startsWith('file:') && prepared.get(canonical(config.root, url));
    if (!code) return nextLoad(url, context);
    return { format: 'module', source: fs.readFileSync(code, 'utf8'), shortCircuit: true };
  } });
  // The receipt is opened at startup, so writing it at exit needs no new access to the folder.
  const report = path.join(config.output, `${process.pid}-${threadId}-${randomUUID()}.json`);
  let pending = null;
  try {
    pending = fs.openSync(`${report}${PENDING}`, 'wx');
  } catch (error) {
    console.error(`Coverage receipt ${report} could not be opened: ${error.message}`);
  }
  process.on('exit', () => {
    // A lost receipt is a failed measurement, never a failed test: nothing here may throw, or the
    // test whose assertions passed would fail (DYD-2355, DYD-2498).
    try {
      publishReceipt(pending, report);
    } catch (error) {
      try { console.error(`Coverage receipt ${report} was not published: ${error.message}`); } catch { /* none left */ }
    }
  });
}

function publishReceipt(pending, report) {
  if (pending === null) throw new Error('its pending file was never opened');
  let body, unserializable = null;
  try {
    body = JSON.stringify(globalThis.__dydo_ts_coverage__ || {});
  } catch (error) {
    unserializable = error;
    body = `unserializable: ${error.message}`;
  }
  // A nonempty pending receipt left unpublished is how the campaign learns of the loss.
  fs.writeSync(pending, body);
  fs.closeSync(pending);
  if (unserializable) throw unserializable;
  fs.renameSync(`${report}${PENDING}`, report);
}

// Receipts written at exit but never published; any one leaves the report incomplete. An empty
// pending receipt is a process killed before its exit, which publishes nothing.
function unpublishedReceipts(output) {
  return fs.readdirSync(output).filter(name => name.endsWith(PENDING))
    .filter(name => fs.statSync(path.join(output, name)).size > 0);
}

function typescriptCampaign(configFile, command) {
  const config = JSON.parse(fs.readFileSync(configFile, 'utf8'));
  fs.mkdirSync(config.output, { recursive: true });
  const preparedRoot = path.join(path.dirname(config.output), 'instrumented');
  fs.mkdirSync(preparedRoot);
  config.prepared = {};
  for (const [index, target] of config.targets.entries()) {
    const filename = path.resolve(config.root, target);
    const prepared = path.join(preparedRoot, `${index}.js`);
    const source = fs.readFileSync(filename, 'utf8').replaceAll('\r\n', '\n');
    fs.writeFileSync(prepared, typescriptSource(source, filename).code);
    config.prepared[canonical(config.root, filename)] = prepared;
  }
  const preparedConfig = path.join(preparedRoot, 'config.json');
  fs.writeFileSync(preparedConfig, JSON.stringify(config));
  const env = { ...process.env, DYDO_TYPESCRIPT_COVERAGE: preparedConfig,
    NODE_OPTIONS: `${process.env.NODE_OPTIONS || ''} --disable-warning=ExperimentalWarning --require ${JSON.stringify(__filename)}` };
  const result = spawnSync(process.execPath, command, { cwd: config.cwd, stdio: 'inherit', env });
  if (result.error) throw result.error;
  if (!Number.isInteger(result.status)) return 130;
  // The suite's own reporter decides failed tests; a passing run that lost a receipt has no report.
  const lost = unpublishedReceipts(config.output);
  if (result.status === 0 && lost.length) {
    throw new Error(`${lost.length} coverage receipts were not written after the tests passed:\n${lost.join('\n')}`);
  }
  return result.status;
}

function main(args = process.argv.slice(2)) {
  if (args[0] === '--typescript-run') return typescriptCampaign(args[1], args.slice(2));
  if (args[0] === '--suite-run') return suiteRun(args[1], args.slice(2));
  if (args[0] === '--typescript-denominator') {
    const config = JSON.parse(fs.readFileSync(args[1], 'utf8'));
    process.stdout.write(JSON.stringify(typescriptDenominator(config.root, config.targets)));
    return 0;
  }
  const values = {};
  for (let index = 0; index < args.length; index += 2) values[args[index]] = args[index + 1];
  if (!values['--root'] || !values['--output'] || !values['--targets-json'] || !values['--command-json']) return 2;
  return campaign(values['--root'], values['--output'], JSON.parse(values['--targets-json']), JSON.parse(values['--command-json']));
}

module.exports = { canonicalRows, rawFunctions, join, typescriptSource, typescriptDenominator };
if (process.env.DYDO_TYPESCRIPT_COVERAGE) typescriptHook();
if (require.main === module) {
  try { process.exitCode = main(); } catch (error) { console.error(error.message); process.exitCode = 2; }
}
