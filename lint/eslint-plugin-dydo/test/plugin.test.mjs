import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import dydo, { guardClassOrder } from 'eslint-plugin-dydo';
import { createPlugin } from '../plugin.mjs';

const manifest = JSON.parse(readFileSync(new URL('../package.json', import.meta.url), 'utf8'));

test('contract: DR 075 §3 and DYD-3011, the package recommends stepdown at error', () => {
  assert.deepEqual(dydo.meta, { name: manifest.name, version: manifest.version, namespace: 'dydo' });
  assert.deepEqual(Object.keys(dydo.rules), ['stepdown']);
  assert.equal(typeof dydo.rules.stepdown.create, 'function');
  assert.equal(dydo.rules.stepdown.meta.fixable, 'code');
  assert.deepEqual(Object.keys(dydo.configs), ['recommended']);
  assert.equal(dydo.configs.recommended.name, 'dydo/recommended');
  assert.deepEqual(Object.keys(dydo.configs.recommended.plugins), ['dydo']);
  assert.equal(dydo.configs.recommended.plugins.dydo, dydo);
  assert.deepEqual(dydo.configs.recommended.rules, { 'dydo/stepdown': 'error' });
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
