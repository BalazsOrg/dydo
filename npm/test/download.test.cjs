'use strict';
const assert = require('node:assert/strict');
const { execFileSync } = require('node:child_process');
const fs = require('node:fs');
const path = require('node:path');
const { test } = require('node:test');
const { installFixture } = require('./install.test.cjs');
const { version } = require('../package.json');

const windowsArchive = Buffer.from(
  'UEsDBBQAAAAAAAAAIVz2yRSqDgAAAA4AAAAIAAAAZHlkby5leGViaW5hcnkgZml4dHVyZVBLAQIUAxQA' +
  'AAAAAAAAIVz2yRSqDgAAAA4AAAAIAAAAAAAAAAAAAACAAQAAAABkeWRvLmV4ZVBLBQYAAAAAAQABADYAAAA0AAAAAAA=',
  'base64'
);

// Job: contract: npm/README.md Installation and release.yml build matrix, fetch the matching dydo release.
for (const [system, cpu, asset] of [
  ['linux', 'x64', 'dydo-linux-x64.tar.gz'],
  ['linux', 'arm64', 'dydo-linux-arm64.tar.gz'],
  ['darwin', 'x64', 'dydo-osx-x64.tar.gz'],
  ['darwin', 'arm64', 'dydo-osx-arm64.tar.gz'],
  ['win32', 'x64', 'dydo-win-x64.zip'],
]) {
  test(`postinstall follows the release redirects and installs ${asset}`, t => {
    const app = installFixture(t, system, cpu);
    if (system === 'win32') {
      if (process.platform === 'win32' && /['\[\]]/.test(app.root)) {
        throw new Error('Choose a temporary path without quotes or wildcard brackets for Expand-Archive');
      }
      fs.writeFileSync(path.join(app.root, 'asset'), windowsArchive);
      // Expand-Archive took 18 to 32 seconds on a hosted Windows runner; the limit is there to stop a hang.
      if (process.platform === 'win32') app.options.timeout = 120_000;
    } else {
      fs.writeFileSync(path.join(app.root, 'dydo'), 'binary fixture');
      execFileSync('tar', ['-czf', 'asset', 'dydo'], app.options);
    }
    const result = app.install('release');
    assert.equal(result.status, 0, result.stderr);
    assert.deepEqual(fs.readFileSync(app.requests, 'utf8').trim().split('\n'), [
      `https://github.com/bodnarbalazs/dydo/releases/download/v${version}/${asset}`,
      'https://fixture.invalid/moved',
      'https://fixture.invalid/release',
    ]);
    assert.equal(fs.readFileSync(app.binary, 'utf8'), 'binary fixture');
    assert.equal(fs.readFileSync(app.marker, 'utf8'), version);
    assert.deepEqual(fs.readdirSync(app.native).sort(), ['.version', path.basename(app.binary)]);
    if (process.platform !== 'win32' && system !== 'win32') {
      fs.accessSync(app.binary, fs.constants.X_OK);
    }
  });
}

// Job: trap: reinstalling a current package offline must not require a second release download.
test('a current native install is reusable without network access', t => {
  const app = installFixture(t);
  fs.mkdirSync(app.native);
  fs.writeFileSync(app.binary, 'keep');
  fs.writeFileSync(app.marker, `${version}\n`);
  const result = app.install();
  assert.equal(result.status, 0, result.stderr);
  assert.equal(fs.existsSync(app.requests), false);
  assert.equal(fs.readFileSync(app.binary, 'utf8'), 'keep');
});

// Job: trap: a release CDN redirect loop can stall npm indefinitely.
test('postinstall stops a redirect loop and reports the cause', t => {
  const app = installFixture(t);
  const result = app.install('loop');
  assert.equal(result.status, 1, result.stderr);
  assert.match(result.stderr, /too many redirects/i);
  assert.equal(fs.readFileSync(app.requests, 'utf8').trim().split('\n').length, 6);
  assert.deepEqual(fs.readdirSync(app.native), []);
});

// Job: trap: losing the connection before an HTTP response must still give recovery instructions.
test('postinstall reports a request error and the offline alternative', t => {
  const app = installFixture(t);
  const result = app.install('offline');
  assert.equal(result.status, 1, result.stderr);
  assert.match(result.stderr, /network unavailable/);
  assert.match(result.stderr, /dotnet tool install -g dydo/);
  assert.deepEqual(fs.readdirSync(app.native), []);
});

// Job: trap: a failed write leaves a partial release taking up the last disk space.
test('postinstall removes the partial archive on a full disk', t => {
  const app = installFixture(t);
  fs.writeFileSync(path.join(app.root, 'asset'), 'binary fixture');
  const result = app.install('full disk');
  assert.equal(result.status, 1, result.stderr);
  assert.match(result.stderr, /disk full/);
  assert.deepEqual(fs.readdirSync(app.native), []);
});
