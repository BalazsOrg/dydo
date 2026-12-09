import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import dydo from '../index.mjs';
import { createPlugin } from '../plugin.mjs';

const manifest = JSON.parse(readFileSync(new URL('../package.json', import.meta.url), 'utf8'));

test('contract: DR 075 §3, the plugin names itself after its package and ships no rule yet', () => {
  assert.deepEqual(dydo.meta, { name: manifest.name, version: manifest.version, namespace: 'dydo' });
  assert.deepEqual(dydo.rules, {});
  assert.deepEqual(Object.keys(dydo.configs), ['recommended']);
  assert.equal(dydo.configs.recommended.plugins.dydo, dydo);
  assert.deepEqual(dydo.configs.recommended.rules, {});
});

test('contract: DR 075 §3, a rule added to the set is on at error in recommended with no other edit', () => {
  const rule = { meta: { type: 'problem', schema: [] }, create: () => ({}) };
  const plugin = createPlugin({ name: manifest.name, version: manifest.version }, { 'probe-rule': rule });
  assert.deepEqual(plugin.configs.recommended.rules, { 'dydo/probe-rule': 'error' });
  assert.equal(plugin.configs.recommended.plugins.dydo, plugin);
  assert.equal(plugin.rules['probe-rule'], rule);
});
