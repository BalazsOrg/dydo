'use strict';
const assert = require('node:assert/strict');
const { spawnSync } = require('node:child_process');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { test } = require('node:test');
const pkg = require('../package.json');

function copyPackage(root) {
  const literalPath = /^\w[\w.-]*(?:\/\w[\w.-]*)*$/;
  assert.ok(Array.isArray(pkg.files), 'Expected a package files list');
  for (const entry of ['package.json', ...pkg.files]) {
    const relative = entry.replace(/\/$/, '');
    assert.match(relative, literalPath, 'Expected a relative package file or directory: ' + entry);
    let parent = path.dirname(__dirname);
    for (const part of relative.split('/').slice(0, -1)) {
      parent = path.join(parent, part);
      assert.ok(fs.lstatSync(parent).isDirectory(), 'Expected a package directory, not a link: ' + parent);
    }
    fs.cpSync(path.join(__dirname, '..', relative), path.join(root, relative), {
      recursive: true,
      filter(source) {
        const stat = fs.lstatSync(source);
        assert.ok(stat.isFile() || stat.isDirectory(), 'Unsupported package entry: ' + source);
        return true;
      },
    });
  }
  const postinstall = pkg.scripts.postinstall.split(' ');
  assert.equal(postinstall.length, 2, 'Expected node and a single postinstall script');
  assert.equal(postinstall[0], 'node');
  for (const script of [pkg.bin.dydo, postinstall[1]]) {
    assert.match(script, literalPath, 'Expected a relative package script: ' + script);
    assert.ok(fs.lstatSync(path.join(root, script)).isFile(), 'Expected a packaged script: ' + script);
  }
}

function packageFixture(t) {
  const temp = fs.realpathSync(os.tmpdir());
  if (path.dirname(temp) === temp) throw new Error('Choose a temporary directory below the filesystem root');
  const root = fs.mkdtempSync(path.join(temp, 'dydo package-'));
  t.after(() => fs.rmSync(root, { recursive: true, force: true, maxRetries: 3 }));
  copyPackage(root);
  const windows = process.platform === 'win32';
  const env = {
    HOME: root, USERPROFILE: root, TMP: root, TEMP: root, TMPDIR: root,
    PATH: '/usr/bin:/bin',
  };
  // QUIRK(Node): spawn inherits NODE_V8_COVERAGE even with a replacement environment.
  if (process.env.NODE_V8_COVERAGE) env.NODE_V8_COVERAGE = path.join(root, 'v8');
  if (windows) {
    env.SystemRoot = process.env.SystemRoot;
    const system = path.join(env.SystemRoot, 'System32');
    env.PATH = [system, path.join(system, 'WindowsPowerShell', 'v1.0')].join(';');
    env.APPDATA = env.LOCALAPPDATA = root;
  }
  const native = path.join(root, 'native');
  const binary = path.join(native, windows ? 'dydo.exe' : 'dydo');
  const options = { cwd: root, env, timeout: 15000, windowsHide: true, encoding: 'utf8' };
  function run(args, input) {
    const result = spawnSync(process.execPath, args, { ...options, input });
    assert.ifError(result.error);
    assert.equal(result.signal, null, result.stderr);
    return result;
  }
  function command(name, code) {
    fs.mkdirSync(native);
    if (windows) fs.copyFileSync(process.execPath, binary);
    else fs.symlinkSync(process.execPath, binary);
    fs.writeFileSync(path.join(root, name), code);
  }
  return { root, native, binary, options, run, command, launcher: pkg.bin.dydo };
}

module.exports = { packageFixture };

if (require.main === module) {
  // Job: contract: DYD-105 preserves dydo arguments, standard streams and native exit status.
  for (const status of [0, 23]) {
    test(`dydo forwards a hook request and native exit ${status}`, t => {
      const app = packageFixture(t);
      fs.writeFileSync(path.join(app.root, 'console.cjs'), `
        const cp = require('node:child_process');
        const spawn = cp.spawn;
        cp.spawn = (file, args, options) => {
          if (options.windowsHide) throw new Error('ordinary command lost its console');
          return spawn(file, args, options);
        };
      `);
      app.command('guard', `
        const input = require('node:fs').readFileSync(0, 'utf8');
        console.log(JSON.stringify([process.argv.slice(2), input, process.env.DYDO_STATECHART_NPM_LIFETIME]));
        console.error('hook diagnostic');
        process.exitCode = ${status};
      `);
      const args = ['--flag', 'two words', '', 'x"y', 'a&b', 'C:\\path with spaces\\file', 'é', '--', 'statechart'];
      const input = '{"tool_name":"Bash"}\n';
      const result = app.run(['--require', './console.cjs', app.launcher, 'guard', ...args], input);
      assert.equal(result.status, status, result.stderr);
      assert.equal(result.stdout.trim(), JSON.stringify([args, input, null]));
      assert.equal(result.stderr.trim(), 'hook diagnostic');
    });
  }

  // Job: trap: a skipped postinstall leaves a command on PATH with no binary to run.
  test('dydo gives reinstall and .NET recovery when the binary is absent', t => {
    const app = packageFixture(t);
    const result = app.run([app.launcher, 'check']);
    assert.equal(result.status, 2, result.stderr);
    assert.match(result.stderr, /binary not found/i);
    assert.match(result.stderr, /npm install -g dydo/);
    assert.match(result.stderr, /dotnet tool install -g dydo/);
  });

  // Job: contract: DYD-105 distinguishes a synchronous Windows spawn exception from a handled launch error.
  test('an invalid Windows executable surfaces the synchronous spawn failure', t => {
    const app = packageFixture(t);
    fs.mkdirSync(app.native);
    fs.writeFileSync(app.binary, 'invalid executable');
    const args = [app.launcher, 'check'];
    if (process.platform !== 'win32') {
      fs.writeFileSync(path.join(app.root, 'windows.cjs'),
        "require('node:child_process').spawn = () => { throw new Error('spawn UNKNOWN'); };");
      args.unshift('--require', './windows.cjs');
    }
    const result = app.run(args);
    assert.equal(result.status, 1, result.stderr);
    assert.match(result.stderr, /spawn UNKNOWN/);
    assert.doesNotMatch(result.stderr, /Error launching dydo/);
  });

  // Job: trap: a native file can exist but fail to start, losing the reason for the launch failure.
  test('a rejected spawn reports the OS error and exits 2', t => {
    const app = packageFixture(t);
    fs.mkdirSync(app.native);
    fs.writeFileSync(app.binary, 'non-executable', { mode: 0o600 });
    const args = [app.launcher, 'check'];
    if (process.platform === 'win32') {
      fs.writeFileSync(path.join(app.root, 'denied.cjs'), `
        require('node:child_process').spawn = () => {
          const child = new (require('node:events').EventEmitter)();
          process.nextTick(() => child.emit('error', new Error('spawn EACCES')));
          return child;
        };
      `);
      args.unshift('--require', './denied.cjs');
    }
    const result = app.run(args);
    assert.equal(result.status, 2, result.stderr);
    assert.match(result.stderr, /Error launching dydo: .*EACCES/);
  });

  // Job: trap: a signal leaves no native exit code and can accidentally become success.
  test('a terminated command fails the caller with exit 1', t => {
    const app = packageFixture(t);
    app.command('check', "process.stdout.write('started', () => process.kill(process.pid, 'SIGTERM'));");
    const result = app.run([app.launcher, 'check']);
    assert.equal(result.stdout.trim(), 'started', result.stderr);
    assert.equal(result.status, 1, result.stderr);
  });
}
