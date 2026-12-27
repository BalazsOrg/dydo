import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { Linter } from '../../../DynaDocs.Tests/coverage/ordering-tools.mjs';
import dydo from 'eslint-plugin-dydo';
import { lint } from './harness.mjs';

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
