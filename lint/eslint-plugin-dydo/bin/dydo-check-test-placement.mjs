#!/usr/bin/env node
import { readdirSync } from 'node:fs';
import { basename, join } from 'node:path';

function checkDirectory(directory) {
  for (const entry of readdirSync(directory, { withFileTypes: true })) {
    const path = join(directory, entry.name);
    if (entry.isDirectory()) {
      if (entry.name !== '__tests__') checkDirectory(path);
    } else if (entry.isFile() && /\.(test|spec)\./.test(entry.name)) {
      console.error(`${path} belongs in its concept folder's __tests__/ directory.`);
      process.exitCode = 1;
    }
  }
}

if (process.argv.length !== 3) {
  const command = basename(process.argv[1]) === 'check.mjs'
    ? 'node tools/frontend-test-placement/check.mjs'
    : 'dydo-check-test-placement';
  console.error(`Usage: ${command} <frontend-source-directory>`);
  process.exitCode = 2;
} else {
  checkDirectory(process.argv[2]);
}
