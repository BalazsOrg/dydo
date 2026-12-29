import assert from 'node:assert/strict';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { fileSystemLifetimeMs, isPublishedFile } from '../lib/published-surface.mjs';

const project = (t) => {
  const root = mkdtempSync(join(tmpdir(), 'eslint-plugin-dydo-lifetime-'));
  t.after(() => rmSync(root, { recursive: true, force: true }));
  t.mock.timers.enable({ apis: ['Date'], now: 0 });
  return root;
};

const manifest = (folder, target) => writeFileSync(join(folder, 'package.json'), JSON.stringify({ exports: { '.': target } }));

test('contract: DR 074 §6, an edited package.json counts once the file system lifetime has passed', (t) => {
  const root = project(t);
  const file = join(root, 'index.js');
  manifest(root, './index.js');
  assert.equal(isPublishedFile(file), true);

  manifest(root, './other.js');
  t.mock.timers.tick(fileSystemLifetimeMs - 1);
  assert.equal(isPublishedFile(file), true);
  t.mock.timers.tick(1);
  assert.equal(isPublishedFile(file), false);
});

test('contract: DR 074 §6, a nearer package.json counts once the file system lifetime has passed', (t) => {
  const root = project(t);
  const nested = join(root, 'nested');
  const file = join(nested, 'index.js');
  mkdirSync(nested);
  manifest(root, './nested/index.js');
  assert.equal(isPublishedFile(file), true);

  manifest(nested, './other.js');
  t.mock.timers.tick(fileSystemLifetimeMs - 1);
  assert.equal(isPublishedFile(file), true);
  t.mock.timers.tick(1);
  assert.equal(isPublishedFile(file), false);
});
