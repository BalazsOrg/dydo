'use strict';
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { test } = require('node:test');
const { packageFixture } = require('./launcher.test.cjs');
const pkg = require('../package.json');

function releaseService() {
  const fs = require('node:fs');
  const os = require('node:os');
  const { Readable } = require('node:stream');
  const { SYSTEM, CPU, RESPONSE } = process.env;
  os.platform = () => SYSTEM;
  os.arch = () => CPU;
  const moved = 'https://fixture.invalid/moved';
  const asset = 'https://fixture.invalid/release';
  let redirects = 0;
  if (RESPONSE === 'full disk') {
    const { Writable } = require('node:stream');
    fs.createWriteStream = destination => new Writable({
      write(...args) {
        const [chunk, , done] = args;
        fs.writeFileSync(destination, chunk.subarray(0, 3));
        done(new Error('disk full'));
      },
    });
  }
  require('node:https').get = (url, callback) => {
    fs.appendFileSync('requests', url + '\n');
    if (RESPONSE === 'offline') {
      const request = new (require('node:events').EventEmitter)();
      process.nextTick(() => request.emit('error', new Error('network unavailable')));
      return request;
    }
    let statusCode = 404;
    let location;
    if (RESPONSE === 'loop' && redirects++ < 10) {
      statusCode = 302;
      location = 'https://fixture.invalid/loop';
    } else if (RESPONSE === 'full disk') {
      statusCode = 200;
    } else if (RESPONSE === 'release') {
      if (url === asset) statusCode = 200;
      else if (url === moved) {
        statusCode = 302;
        location = asset;
      } else {
        statusCode = 301;
        location = moved;
      }
    }
    const body = statusCode === 200 ? fs.readFileSync('asset') : '';
    const response = Readable.from([body]);
    response.statusCode = statusCode;
    response.headers = { location };
    process.nextTick(callback, response);
    return response;
  };
}

function installFixture(t, system = 'linux', cpu = 'x64') {
  const app = packageFixture(t);
  const { root, native, options, run } = app;
  fs.writeFileSync(path.join(root, 'offline.cjs'), `(${releaseService})();`);
  const requests = path.join(root, 'requests');
  const marker = path.join(native, '.version');
  const binary = path.join(native, system === 'win32' ? 'dydo.exe' : 'dydo');
  Object.assign(options.env, { SYSTEM: system, CPU: cpu });
  function install(response = 'missing') {
    options.env.RESPONSE = response;
    const args = pkg.scripts.postinstall.split(' ');
    assert.equal(args.shift(), 'node');
    return run(['--permission', '--allow-child-process', '--allow-fs-read=.', '--allow-fs-write=.',
      '--require', './offline.cjs', ...args]);
  }
  return { ...app, install, requests, marker, binary };
}

module.exports = { installFixture };

if (require.main === module) {
  // Job: trap: a matching version without its executable must not suppress a repair download.
  test('postinstall retries a missing binary and reports the exact failed release', t => {
    const app = installFixture(t);
    fs.mkdirSync(app.native);
    fs.writeFileSync(app.marker, pkg.version);
    const result = app.install();
    assert.equal(result.status, 1, result.stderr);
    assert.match(result.stderr, /HTTP 404/);
    assert.ok(result.stderr.includes(`https://github.com/bodnarbalazs/dydo/releases/tag/v${pkg.version}\n`), result.stderr);
    assert.match(result.stderr, /dotnet tool install -g dydo/);
    assert.deepEqual(fs.readdirSync(app.native), ['.version']);
  });

  // Job: trap: binaries from an older package must not satisfy an upgrade or acquire a new marker on failure.
  test('a broken archive leaves an upgrade eligible for retry', t => {
    const app = installFixture(t);
    fs.mkdirSync(app.native);
    fs.writeFileSync(app.marker, '2.0.0');
    fs.writeFileSync(app.binary, 'previous release');
    fs.writeFileSync(path.join(app.root, 'asset'), 'truncated');
    const result = app.install('release');
    assert.equal(result.status, 1, result.stderr);
    assert.match(result.stderr, /failed to download/i);
    assert.equal(fs.readFileSync(app.marker, 'utf8'), '2.0.0');
  });

  // Job: trap: an unsupported architecture should warn at install and give a usable alternative at launch.
  test('unsupported hosts can finish npm install but cannot launch a mismatched binary', t => {
    const app = installFixture(t, 'linux', 'riscv64');
    const warning = app.install();
    assert.equal(warning.status, 0, warning.stderr);
    assert.equal(fs.existsSync(app.requests), false);
    const refused = app.run(['--require', './offline.cjs', app.launcher, 'check']);
    assert.equal(refused.status, 2, refused.stderr);
    for (const result of [warning, refused]) {
      assert.match(result.stderr, /unsupported platform.*linux-riscv64/i);
      assert.match(result.stderr, /dotnet tool install -g dydo/);
    }
  });
}
