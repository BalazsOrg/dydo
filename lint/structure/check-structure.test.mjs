import assert from 'node:assert/strict';
import { execFileSync, spawnSync } from 'node:child_process';
import { copyFileSync, existsSync, mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';

const checker = fileURLToPath(new URL('./check-structure.mjs', import.meta.url));

function run(args, expectedExit, input, entry = checker) {
  const { status, stderr, stdout, error } = spawnSync(process.execPath, [entry, ...args], {
    cwd: new URL('../../', import.meta.url),
    input,
    encoding: 'utf8',
  });
  assert.ifError(error);
  assert.equal(status, expectedExit, `exit ${status}, expected ${expectedExit}\n${stderr}${stdout}`);
  return stderr.trim().split('\n').filter(Boolean);
}

function check(stack, paths, expectedExit) {
  return run([stack, '-'], expectedExit, paths.join('\0') + '\0');
}

function files(folder, count, suffix) {
  return Array.from(Array(count).keys(), i => `${folder}/part${i}${suffix}`);
}

// Job: trap: DYD-3006, installed users were directed to a missing checkout script.
test('invalid arguments show the command for the entry point in use', () => {
  const bin = fileURLToPath(new URL('../eslint-plugin-dydo/bin/dydo-check-structure.mjs', import.meta.url));
  for (const [entry, command] of [
    [bin, 'dydo-check-structure'],
    [checker, 'node lint/structure/check-structure.mjs'],
  ]) {
    const [usage, guidance] = run([], 2, undefined, entry);
    assert.equal(usage, `Usage: ${command} <backend|frontend> <directory> [--source-root <directory>]`);
    assert.match(guidance, /defaults to the Git worktree/);
    assert.match(guidance, /Use - for source-relative git ls-files -z input/);
  }
});

// Job: trap: DYD-4252, on Windows a git.exe the checked repository holds ran in place of the installed git.
test('a git.exe in the checked repository is not taken for the installed git', {
  skip: process.platform !== 'win32' && 'only Windows looks in the current folder before PATH',
}, t => {
  const repository = mkdtempSync(join(tmpdir(), 'dydo-structure-'));
  t.after(() => rmSync(repository, { recursive: true, force: true }));
  writeFileSync(join(repository, 'index.ts'), 'export {};\n');
  for (const args of [['init', '-q'], ['add', 'index.ts']]) execFileSync('git', args, { cwd: repository });
  copyFileSync(join(process.env.SystemRoot, 'System32', 'cmd.exe'), join(repository, 'git.exe'));
  assert.deepEqual(run(['frontend', repository], 0), []);
});

// Job: trap: DYD-4282, git ran the program the checked repository's own config names in core.fsmonitor.
test("a program the checked repository's git config names does not run", {
  skip: process.platform === 'win32' && 'the configured program is a /bin/sh script',
}, t => {
  const repository = mkdtempSync(join(tmpdir(), 'dydo-structure-'));
  t.after(() => rmSync(repository, { recursive: true, force: true }));
  writeFileSync(join(repository, 'index.ts'), 'export {};\n');
  writeFileSync(join(repository, 'monitor.sh'), '#!/bin/sh\ntouch "$(dirname "$0")/ran"\n', { mode: 0o755 });
  for (const args of [['init', '-q'], ['add', 'index.ts'], ['config', 'core.fsmonitor', join(repository, 'monitor.sh')]]) {
    execFileSync('git', args, { cwd: repository });
  }
  for (const root of [[], ['--source-root', repository]]) assert.deepEqual(run(['frontend', repository, ...root], 0), []);
  assert.ok(!existsSync(join(repository, 'ran')));
});

// Job: trap: DYD-4283, git fetched an object the checked repository lacks, by a program its own config names.
test("a program the checked repository's git config names for fetching does not run", {
  skip: process.platform === 'win32' && 'the configured program is a /bin/sh command',
}, t => {
  const repository = mkdtempSync(join(tmpdir(), 'dydo-structure-'));
  t.after(() => rmSync(repository, { recursive: true, force: true }));
  const git = (...args) => execFileSync('git', ['-c', 'user.name=t', '-c', 'user.email=t@example.invalid', ...args], { cwd: repository, encoding: 'utf8' });
  for (const folder of ['src', 'deep/inner']) {
    mkdirSync(join(repository, folder), { recursive: true });
    writeFileSync(join(repository, folder, 'index.ts'), 'export {};\n');
  }
  git('init', '-q');
  git('add', '.');
  git('commit', '-q', '-m', 'one');
  git('sparse-checkout', 'init', '--cone', '--sparse-index');
  git('sparse-checkout', 'set', 'src');
  const [, tree] = git('ls-files', '--sparse', '-s').match(/ ([0-9a-f]+) 0\tdeep\/$/m);
  rmSync(join(repository, '.git/objects', tree.slice(0, 2), tree.slice(2)));
  for (const [name, value] of [['core.repositoryformatversion', '1'], ['extensions.partialClone', 'origin'],
    ['remote.origin.promisor', 'true'], ['remote.origin.url', join(repository, 'absent')],
    ['remote.origin.uploadpack', `touch '${repository}/ran';`]]) git('config', name, value);
  const { status, stderr } = spawnSync(process.execPath, [checker, 'frontend', repository], { encoding: 'utf8' });
  assert.ok(!existsSync(join(repository, 'ran')), 'the configured program ran');
  assert.equal(status, 2, stderr);
  assert.match(stderr, /git could not list every file: [^]*error: Could not read/);
});

// Job: contract: DYD-1610 via LC-1977 G5 and LC-1976 G2, at most 15 direct source files.
test('backend counts direct C# files and frontend counts non-test sources including the index', () => {
  const backend = files('Publishing/Review', 15, '.cs');
  const frontend = [
    ...files('player/spacing', 11, '.ts'),
    'player/spacing/grid.css', 'player/spacing/Grid.tsx',
    'player/spacing/measure.mts', 'player/spacing/layout.mjs',
  ];
  assert.match(check('backend', [...backend, 'Publishing/Review/Result.cs'], 1).join('\n'),
    /^Publishing\/Review: folder-size: 16 .*limit 15/);
  assert.match(check('frontend', [...frontend, 'player/spacing/index.ts'], 1).join('\n'),
    /^player\/spacing: folder-size: 16 .*limit 15/);
  assert.deepEqual(check('backend', [
    ...backend, 'Publishing/Review/Decisions/Vote.cs', 'Publishing/Review/Review.csproj',
    ...files('Data/Migrations', 16, '.cs'),
  ], 0), []);
  assert.deepEqual(check('frontend', [
    ...frontend, 'player/spacing/tempo/ticks.ts', 'player/spacing/grid.test.tsx',
    'player/spacing/layout.spec.ts', ...files('player/spacing/__tests__', 16, '.ts'),
    ...files('generated/api', 16, '.ts'),
  ], 0), []);
});

// Job: contract: DYD-1610 via LC-1977 G1 and LC-1976 G5, name folders by concept at every depth.
test('catch-alls are reported once per folder, including ancestors with no direct sources', () => {
  const backend = check('backend', [
    'Publishing/Services/Review/Approve.cs', 'Publishing/Services/Review/Reject.cs',
    'Publishing/Services/Interfaces/IReview.cs', 'Auth/UTILS/Policy.cs',
    'Auth/ServiceAccounts/Services.cs', 'bin/Helpers/Output.cs', 'obj/Common/Output.cs',
  ], 1);
  assert.deepEqual(backend.map(line => line.split(': ')[0]).sort(), [
    'Auth/UTILS', 'Publishing/Services', 'Publishing/Services/Interfaces',
  ]);
  const frontend = check('frontend', [
    'components/misc/icons/play.svg', 'features/editor/shared/palette.ts',
    'shared/lib/color/format.ts', 'shared/ui/icons/play.svg', 'features/editor/icon-utils/play.ts',
    'features/editor/__mocks__/helpers/render.ts', 'generated/types/models.ts',
  ], 1);
  assert.deepEqual(frontend.map(line => line.split(': ')[0]).sort(), [
    'components', 'components/misc', 'features/editor/shared',
  ]);
  for (const message of [...backend, ...frontend]) assert.match(message, /: catch-all:/);
});

// Job: trap: DYD-2980 and DYD-2990, selecting a directory lost its depth relative to the source root.
test('only shared directly under the declared frontend source root is allowed', () => {
  const root = 'lint/structure/fixtures/frontend';
  const shared = `${root}/shared`;
  const nested = `${root}/features/player/shared`;

  function expectCatchAll(stack, directory, ...options) {
    const findings = run([stack, directory, ...options], 1);
    assert.deepEqual(findings.map(line => line.split(': ', 2)), [[directory, 'catch-all']]);
  }

  expectCatchAll('backend', shared);
  expectCatchAll('frontend', shared);
  assert.deepEqual(run(['frontend', shared, '--source-root', root], 0), []);
  expectCatchAll('frontend', nested, '--source-root', root);
  assert.match(run(['frontend', shared, '--source-root', `${root}/features`], 2).join('\n'), /inside the source root/);
});

// Job: trap: DYD-2982, a nested generated folder hid handwritten code from both checks.
test('only the frontend output tree at the source root is exempt', () => {
  const output = ['generated/components/play.ts', ...files('generated', 16, '.ts')];
  assert.deepEqual(check('frontend', output, 0), []);
  const nested = check('frontend', output.map(path => `features/player/${path}`), 1);
  assert.match(nested.join('\n'), /^features\/player\/generated\/components: catch-all:/m);
  assert.match(nested.join('\n'), /^features\/player\/generated: folder-size: 16 /m);
});

// Job: trap: DYD-2983, empty inventory records passed as tracked files.
test('stdin requires a nonempty path for every NUL terminator', () => {
  for (const input of ['', '\0', '\0\0', '\0a.ts\0', 'a.ts\0\0b.ts\0', 'a.ts\0\0', 'a.ts']) {
    assert.match(run(['frontend', '-'], 2, input).join('\n'), /inventory/);
  }
  assert.deepEqual(run(['frontend', '-'], 0, 'shared/lib/color.ts\0'), []);
});
