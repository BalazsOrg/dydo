import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { Linter } from '../../../DynaDocs.Tests/coverage/ordering-tools.mjs';
import dydo from 'eslint-plugin-dydo';

// Job: contract: DR 075 §3 and typescript.md, recommended enforces stepdown at error without a sorter
test('a JS consumer gets caller-first diagnostics and a fix from recommended alone', () => {
  const { name, version } = JSON.parse(readFileSync(new URL('../package.json', import.meta.url), 'utf8'));
  assert.deepEqual(dydo.meta, { name, version, namespace: 'dydo' });
  for (const rule of Object.keys(dydo.rules))
    assert.equal(dydo.configs.recommended.rules['dydo/' + rule], 'error', rule);
  const config = [dydo.configs.recommended];
  const helper = 'function net() { return 10; }';
  const api = 'export function total() { return net(); }';
  const source = helper + '\n' + api;
  const lint = new Linter();
  const messages = lint.verify(source, config);
  assert.ok(messages.length > 0, 'expected a stepdown error');
  for (const message of messages) {
    assert.equal(message.ruleId, 'dydo/stepdown', message.message);
    assert.equal(message.severity, 2, message.message);
  }
  const result = lint.verifyAndFix(source, config);
  assert.equal(result.output, api + '\n' + helper);
  assert.deepEqual(result.messages, []);
});
