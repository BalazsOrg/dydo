import assert from 'node:assert/strict';
import { test } from 'node:test';
import { compilerInvocation, isEnabled, parseConfig, settingsFor } from '../analyzer-config.mjs';
import { analyzerTimes, budgetRun } from '../analyzer-report.mjs';
import { timingRun, timingTable } from '../eslint-timing.mjs';
import { median, verdict } from '../verdict.mjs';

const report = (rows) => [
  'Total analyzer execution time: 1.000 seconds.',
  '',
  'Time (s)    %   Analyzer',
  ...rows,
  '',
  'Total generator execution time: 0.100 seconds.',
  '   0.090   90   Some.Generator (G1)',
].join('\n');

test('contract: DR 075 §3, a rule within the median passes and one above it fails', () => {
  assert.equal(verdict([{ rule: 2, baseline: { a: 1, b: 2, c: 3 } }]).withinBudget, true);
  assert.equal(verdict([{ rule: 2.01, baseline: { a: 1, b: 2, c: 3 } }]).withinBudget, false);
});

test('budget: the verdict is the median of per-run ratios, so one disturbed run neither passes nor fails it', () => {
  const steady = { rule: 1, baseline: { a: 2 } };
  assert.equal(verdict([steady, steady, { rule: 9, baseline: { a: 1 } }]).ratio, 0.5);
  const over = { rule: 3, baseline: { a: 2 } };
  assert.equal(verdict([over, over, { rule: 1, baseline: { a: 9 } }]).withinBudget, false);
});

test('budget: the median of an even count is the mean of the middle two', () => {
  assert.equal(median([4, 1, 3, 2]), 2.5);
  assert.throws(() => median([]));
});

test('analyzer report: times sum per analyzer, below-resolution counts half a millisecond, generators are not analyzers', () => {
  const log = report([
    '   0.500   50   StyleCop.Analyzers, Version=1.3.180.0, Culture=neutral',
    '      0.010    1      StyleCop.Analyzers.MaintainabilityRules.SA1402FileMayOnlyContainASingleType (SA1402)',
    '     <0.001   <1      Dydo.Analyzers.CommentFormAnalyzer (DYDA001)',
  ]);
  const times = analyzerTimes(`${log}\n${log}`);
  assert.deepEqual([...times.keys()], ['StyleCop.Analyzers.MaintainabilityRules.SA1402FileMayOnlyContainASingleType', 'Dydo.Analyzers.CommentFormAnalyzer']);
  assert.equal(times.get('StyleCop.Analyzers.MaintainabilityRules.SA1402FileMayOnlyContainASingleType').seconds, 0.02);
  assert.equal(times.get('Dydo.Analyzers.CommentFormAnalyzer').seconds, 0.001);
});

test('analyzer report: only StyleCop analyzers with an enabled rule form the baseline', () => {
  const log = report([
    '      0.010    1      StyleCop.Analyzers.MaintainabilityRules.SA1402FileMayOnlyContainASingleType (SA1402)',
    '      0.300    1      StyleCop.Analyzers.ReadabilityRules.SA1101PrefixLocalCallsWithThis (SA1101)',
    '      0.020    1      Roslynator.CSharp.Analysis.SomeAnalyzer (RCS1060)',
    '      0.040    1      Dydo.Analyzers.CommentFormAnalyzer (DYDA001)',
  ]);
  const run = budgetRun([{ log, enabled: new Set(['SA1402', 'RCS1060', 'DYDA001']) }], { rule: 'DYDA001', family: 'StyleCop.Analyzers.' });
  assert.deepEqual(run, { rule: 0.04, baseline: { 'StyleCop.Analyzers.MaintainabilityRules.SA1402FileMayOnlyContainASingleType': 0.01 } });
  assert.throws(() => budgetRun([{ log, enabled: new Set(['DYDA001']) }], { rule: 'DYDA001', family: 'StyleCop.Analyzers.' }), /no StyleCop/);
  assert.throws(() => budgetRun([{ log, enabled: new Set(['SA1402']) }], { rule: 'DYDA002', family: 'StyleCop.Analyzers.' }), /one analyzer/);
});

test('analyzer config: the compiler command line names the sources, configs and suppressed ids', () => {
  const log = 'x\n  /sdk/Roslyn/bincore/csc /noconfig /nowarn:S100,DYDA001;1701 /analyzerconfig:/repo/.editorconfig "obj/A B.cs" Program.cs /out:obj/x.dll\n';
  const invocation = compilerInvocation(log, '/repo/app');
  assert.deepEqual(invocation.sources, ['/repo/app/obj/A B.cs', '/repo/app/Program.cs']);
  assert.deepEqual(invocation.configs, ['/repo/.editorconfig']);
  assert.deepEqual([...invocation.noWarn], ['S100', 'DYDA001', '1701']);
});

test('dyd-2472: analyzer config: an absolute source, such as a linked Compile item, is a source and not an option', () => {
  const log = '  /sdk/Roslyn/bincore/csc /noconfig /warnaserror+ /debug- /nowarn:CS1 /analyzerconfig:/repo/.editorconfig /shared/Api.cs "/shared/A B.cs" /out:obj/x.dll Program.cs\n';
  const invocation = compilerInvocation(log, '/repo/app');
  assert.deepEqual(invocation.sources, ['/shared/Api.cs', '/shared/A B.cs', '/repo/app/Program.cs']);
  assert.deepEqual(invocation.configs, ['/repo/.editorconfig']);
});

test('dyd-2479: analyzer config: an absolute source whose first folder holds a - or a + is a source', () => {
  const log = '  /sdk/Roslyn/bincore/csc /noconfig /optimize+ /checked- /dotnet-src/Api.cs /data+docs/Api.cs /out:obj/x.dll\n';
  assert.deepEqual(compilerInvocation(log, '/repo/app').sources, ['/dotnet-src/Api.cs', '/data+docs/Api.cs']);
});

test('analyzer config: an id setting beats its category, a category beats the default, the nearest file wins', () => {
  const root = parseConfig([
    'root = true', '[*.cs]',
    'dotnet_analyzer_diagnostic.category-StyleCop.CSharp.MaintainabilityRules.severity = none',
    'dotnet_diagnostic.SA1402.severity = error',
    '[**/tests/**.cs]', 'dotnet_diagnostic.SA1402.severity = none',
  ].join('\n'), '/repo/.editorconfig');
  const nested = parseConfig('[*.cs]\ndotnet_diagnostic.SA1101.severity = warning\n', '/repo/app/.editorconfig');
  const global = parseConfig('is_global = true\ndotnet_diagnostic.SA1600.severity = error\n', '/sdk/default.globalconfig');
  const configs = [root, nested, global];
  const rule = (id, category, enabledByDefault = true) => ({ id, category, enabledByDefault });
  const maintainability = 'StyleCop.CSharp.MaintainabilityRules';
  const source = settingsFor(configs, '/repo/app/Program.cs');
  assert.equal(isEnabled(source, rule('SA1402', maintainability), new Set()), true);
  assert.equal(isEnabled(source, rule('SA1401', maintainability), new Set()), false);
  assert.equal(isEnabled(source, rule('SA1101', 'StyleCop.CSharp.ReadabilityRules'), new Set()), true);
  assert.equal(isEnabled(source, rule('SA1600', 'StyleCop.CSharp.DocumentationRules'), new Set()), true);
  assert.equal(isEnabled(source, rule('SA0002', 'StyleCop.CSharp.SpecialRules', false), new Set()), false);
  assert.equal(isEnabled(source, rule('SA1402', maintainability), new Set(['SA1402'])), false);
  assert.equal(isEnabled(settingsFor(configs, '/repo/src/tests/unit/A.cs'), rule('SA1402', maintainability), new Set()), false);
  assert.equal(isEnabled(settingsFor(configs, '/repo/src/A.cs'), rule('SA1101', 'StyleCop.CSharp.ReadabilityRules'), new Set()), true);
});

test('eslint timing: the TIMING table reads into rule times, and the baseline is the named set or every other row', () => {
  const output = [
    'Rule               | Time (ms) | Relative',
    ':------------------|----------:|--------:',
    'dydo/comment-forms |     4.000 |    40.0%',
    'no-unused-vars     |     5.000 |    50.0%',
    'curly              |     1.000 |    10.0%',
  ].join('\n');
  const times = timingTable(output);
  assert.deepEqual(timingRun(times, { rule: 'dydo/comment-forms', baseline: ['curly'] }), { rule: 4, baseline: { curly: 1 } });
  assert.deepEqual(timingRun(times, { rule: 'dydo/comment-forms' }).baseline, { 'no-unused-vars': 5, curly: 1 });
  assert.throws(() => timingRun(times, { rule: 'dydo/comment-forms', baseline: ['no-shadow'] }), /no-shadow/);
  assert.throws(() => timingRun(new Map(), { rule: 'dydo/comment-forms' }), /dydo\/comment-forms/);
});
