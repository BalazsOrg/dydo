import { readdirSync } from 'node:fs';
import { join } from 'node:path';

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
  console.error('Usage: node tools/frontend-test-placement/check.mjs <frontend-source-directory>');
  process.exitCode = 2;
} else {
  checkDirectory(process.argv[2]);
}
