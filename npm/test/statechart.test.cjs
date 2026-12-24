'use strict';
const assert = require('node:assert/strict');
const { spawn } = require('node:child_process');
const { once } = require('node:events');
const fs = require('node:fs');
const path = require('node:path');
const { test } = require('node:test');
const { packageFixture } = require('./launcher.test.cjs');

// Job: contract: DR 062 §2 (request and exit 3) and DYD-415 (hidden console and private lifetime pipe).
test('statechart returns the native first-use plan and request unchanged', t => {
  const app = packageFixture(t);
  fs.writeFileSync(path.join(app.root, 'desktop.cjs'), `
    const cp = require('node:child_process');
    const spawn = cp.spawn;
    cp.spawn = (file, args, options) => {
      if (!options.windowsHide) throw new Error('statechart would open a console');
      const child = spawn(file, args, options);
      process.nextTick(() => {
        if (!child.stdin || child.stdin.writableEnded) throw new Error('missing private lifetime pipe');
        child.stdin.emit('error', new Error('native already exited'));
      });
      return child;
    };
  `);
  app.command('statechart', `
    console.log(JSON.stringify({ inputs: process.argv.slice(2), request: process.env.REQUEST }));
    console.error('approval required');
    process.exitCode = 3;
  `);
  const args = ['check', 'two models/model.tla', '--config', 'a b.cfg'];
  app.options.env.REQUEST = path.join(app.root, 'request.json');
  const result = app.run(['--require', './desktop.cjs', app.launcher, 'statechart', ...args]);
  assert.equal(result.status, 3, result.stderr);
  assert.equal(result.stdout.trim(), JSON.stringify({ inputs: args, request: app.options.env.REQUEST }));
  assert.equal(result.stderr.trim(), 'approval required');
});

// Job: contract: DR 062 §5–6 and DYD-415, losing the npm shim ends the native owner: through private stdin, and
// on Windows also through Node, which ties a child to its parent with a job object the system closes at its death.
test('statechart resume observes shim death even while caller stdin stays open', async t => {
  const app = packageFixture(t);
  app.command('statechart', `
    const deadline = setTimeout(() => {
      console.log('owner outlived the shim');
      process.exit(9);
    }, 8000);
    process.stdin.on('data', () => console.log('unexpected caller input'));
    process.stdin.on('end', () => {
      clearTimeout(deadline);
      console.log('owner EOF');
    });
    console.log(JSON.stringify([process.env.DYDO_STATECHART_NPM_LIFETIME, ...process.argv.slice(2)]));
  `);
  const request = path.join(app.root, 'saved request.json');
  const shim = spawn(process.execPath, [app.launcher, 'statechart', 'resume', '--request', request], app.options);
  const closed = once(shim, 'close');
  shim.stdin.write('x');
  let output = '';
  let errors = '';
  shim.stderr.on('data', chunk => { errors += chunk; });
  shim.stdout.on('data', chunk => {
    output += chunk;
    if (output.includes('\n') && !shim.killed) shim.kill('SIGKILL');
  });
  await closed;
  const ready = JSON.stringify(['1', 'resume', '--request', request]);
  // 'close' waits for the owner too, which holds the shim's stdout. Windows may end it before it reads EOF.
  const endings = [ready + '\nowner EOF', ...(process.platform === 'win32' ? [ready] : [])];
  assert.ok(endings.includes(output.trim()), `native output ${output}, stderr ${errors}`);
});
