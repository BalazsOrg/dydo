import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import dydo, { guardClassOrder } from 'eslint-plugin-dydo';
import { createPlugin } from '../plugin.mjs';
import commentForms from '../rules/comment-forms.mjs';
import { lint } from './harness.mjs';

const manifest = JSON.parse(readFileSync(new URL('../package.json', import.meta.url), 'utf8'));

test('contract: DR 075 §3, the package recommends the comment rule and stepdown at error', () => {
  assert.deepEqual(dydo.meta, { name: manifest.name, version: manifest.version, namespace: 'dydo' });
  assert.deepEqual(Object.keys(dydo.rules), ['comment-forms', 'stepdown']);
  assert.equal(dydo.rules['comment-forms'], commentForms);
  assert.equal(typeof dydo.rules.stepdown.create, 'function');
  assert.equal(dydo.rules.stepdown.meta.fixable, 'code');
  assert.deepEqual(Object.keys(dydo.configs), ['recommended']);
  assert.equal(dydo.configs.recommended.name, 'dydo/recommended');
  assert.deepEqual(Object.keys(dydo.configs.recommended.plugins), ['dydo']);
  assert.equal(dydo.configs.recommended.plugins.dydo, dydo);
  assert.deepEqual(dydo.configs.recommended.rules, { 'dydo/comment-forms': 'error', 'dydo/stepdown': 'error' });
});

test('contract: DYD-3011, the exported guard keeps diagnostics but blocks an unconfigured sorter fix', () => {
  const sorter = {
    meta: { fixable: 'code' },
    create(context) {
      return {
        'ClassBody:exit'(node) {
          context.report({ node, message: 'Unexpected order', fix: fixer => fixer.replaceText(node, '{}') });
        },
      };
    },
  };
  const guarded = guardClassOrder(sorter);
  assert.deepEqual(guarded.meta, sorter.meta);
  const reports = [];
  const listeners = guarded.create({
    options: [],
    sourceCode: { getAllComments: () => [] },
    report: report => reports.push(report),
  });
  const body = { type: 'ClassBody', body: [], parent: { type: 'ClassDeclaration' } };
  listeners['ClassBody:exit'](body);
  assert.equal(reports.length, 1);
  assert.equal(reports[0].node, body);
  assert.equal(reports[0].message, 'Unexpected order');
  assert.equal(reports[0].fix ?? null, null);
});

test('contract: DR 075 §3, a rule added to the set is on at error in recommended with no other edit', () => {
  const rule = { meta: { type: 'problem', schema: [] }, create: () => ({}) };
  const plugin = createPlugin({ name: manifest.name, version: manifest.version }, { 'probe-rule': rule });
  assert.deepEqual(plugin.configs.recommended.rules, { 'dydo/probe-rule': 'error' });
  assert.equal(plugin.configs.recommended.plugins.dydo, plugin);
  assert.equal(plugin.rules['probe-rule'], rule);
});

test('contract: DYD-1609 acceptance 6, recommended fails prose at error', () => {
  const [message, ...rest] = lint('// prose\nexport const first = 0;\n', 'internal.js');
  assert.deepEqual(rest, []);
  assert.equal(message.ruleId, 'dydo/comment-forms');
  assert.equal(message.severity, 2);
});

for (const [source, failure] of [
  ['// Why.\nexport const first = 0;\n', 'This comment is not an allowed form.'],
  ['/** Why. */\nexport const first = 0;\n', 'This doc comment is off the published surface'],
  ['// QUIRK(Vendor): Lives in src/app/main beside it.\n', "This comment holds a path ('src/app/main')."],
  ['// QUIRK(Vendor): Read at Name.cs:42 first.\n', "This comment holds a file:line reference ('Name.cs:42')."],
  ['// QUIRK(Vendor): Since ab05c7f it drops.\n', "This comment holds a commit hash ('ab05c7f')."],
  ['// QUIRK(Vendor): Drops it now.\n', "This comment holds a time word ('now.')."],
]) {
  test(`contract: DYD-1609 acceptance 5, the message names the failure and where prose belongs: ${failure}`, () => {
    const [message] = lint(source, 'internal.js');
    assert.ok(message.message.startsWith(failure), message.message);
    assert.ok(message.message.includes('say it in a name, a type or a test, or record it in a DR or an issue'));
    assert.ok(message.message.endsWith('(dydo DR 074).'));
  });
}

test('contract: DYD-1609 acceptance 5, a doc comment message names its tag', () => {
  const [message] = lint('/**\n * One.\n * @remarks Two.\n */\nexport const first = 0;\n', 'index.js');
  assert.ok(message.message.startsWith('This doc comment carries @remarks'), message.message);
});
