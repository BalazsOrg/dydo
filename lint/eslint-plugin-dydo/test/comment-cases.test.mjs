import assert from 'node:assert/strict';
import { readdirSync, readFileSync } from 'node:fs';
import { test } from 'node:test';
import { above, fail, pass, verify } from './harness.mjs';

const folder = new URL('../../comment-cases/', import.meta.url);

const cases = readdirSync(folder).filter((name) => name.endsWith('.json')).sort()
  .flatMap((name) => JSON.parse(readFileSync(new URL(name, folder), 'utf8')));

const keys = ['from', 'comment', 'expect', 'only', 'regraded'];

const expectations = ['pass', 'form', 'reason','surface', 'summary-lines', 'tag-lines', 'tag', 'path', 'file-line', 'hash', 'time-word'];

const rows = cases.filter((row) => row.only === undefined || row.only === 'ts');

test('contract: DR 074 §3, §5 and §7, the shared case table names only known keys, verdicts and languages', () => {
  for (const row of cases) {
    assert.deepEqual(Object.keys(row).filter((key) => !keys.includes(key)), [], row.comment);
    assert.ok(expectations.includes(row.expect), row.comment);
    assert.ok(row.only === undefined || ['cs', 'ts'].includes(row.only), row.comment);
  }
  assert.ok(rows.length > 200);
});

verify('contract: DR 074 §3, §5 and §7, each JS/TS case on the shared table passes or fails for its stated reason', rows.map((row) => {
  const name = `${row.from}: ${row.comment}`;
  return row.expect === 'pass' ? pass(name, above(row.comment)) : fail(name, above(row.comment), row.expect);
}));
