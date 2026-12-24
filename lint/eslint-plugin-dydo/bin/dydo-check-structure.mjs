#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import { basename, isAbsolute, join, posix, relative, sep } from 'node:path';

const limit = 15;
const catchAlls = ['services', 'helpers', 'utils', 'common', 'misc'];
const stacks = new Map([
  ['backend', {
    banned: new Set([...catchAlls, 'interfaces', 'utilities', 'extensions', 'exceptions', 'shared']),
    excluded: new Set(['bin', 'obj', 'migrations']),
    source: name => /\.cs$/i.test(name),
  }],
  ['frontend', {
    banned: new Set([...catchAlls, 'util', 'components', 'hooks', 'types', 'primitives', 'sections', 'constants']),
    outputTree: 'generated',
    excluded: new Set(['__tests__', '__mocks__']),
    source: name => /\.(ts|tsx|mts|mjs|css)$/i.test(name) && !/\.(test|spec)\./i.test(name),
  }],
]);

// Windows starts a bare name from the current folder first, here the repository being checked, which may
// hold a git.exe of its own. So git is started there by the full path of the first one on PATH.
function installedGit() {
  if (process.platform !== 'win32') return 'git';
  const git = (process.env.PATH ?? '').split(';').map(folder => folder.replaceAll('"', ''))
    .filter(folder => /^(?:[a-z]:[\\/]|[\\/]{2})/i.test(folder)).map(folder => join(folder, 'git.exe')).find(existsSync);
  if (!git) throw new Error('git is not on PATH.');
  return git;
}

function directoryListing(directory, sourceRoot) {
  let args = ['ls-files', '-z', '--full-name', '--', '.'];
  if (sourceRoot) {
    const subtree = relative(sourceRoot, directory).split(sep).join('/');
    if (isAbsolute(subtree) || subtree === '..' || subtree.startsWith('../')) {
      throw new Error('The selected directory must be inside the source root.');
    }
    args = ['--literal-pathspecs', 'ls-files', '-z', '--', subtree ? `${subtree}/` : '.'];
  }
  // The checked repository's own config may name a program for git to run: as its file monitor, or to fetch an
  // object that is missing. An older git does not know GIT_NO_LAZY_FETCH, but fetches by no protocol either.
  const { error, status, stdout, stderr } = spawnSync(installedGit(), ['-c', 'core.fsmonitor=false', ...args], {
    env: { ...process.env, GIT_NO_LAZY_FETCH: '1', GIT_ALLOW_PROTOCOL: 'none', LC_ALL: 'C' },
    cwd: sourceRoot || directory, encoding: 'utf8', maxBuffer: 64 * 1024 * 1024, stdio: ['ignore', 'pipe', 'pipe'],
  });
  if (error) throw error;
  // git also ends well when it left out a folder whose object is missing, and says so only here.
  if (status !== 0 || /^error: /m.test(stderr)) throw new Error(`git could not list every file: ${stderr.trim()}`);
  return stdout;
}

function trackedPaths(listing) {
  const paths = listing.split('\0');
  if (paths.pop() !== '' || !paths.length || paths.includes('')) {
    throw new Error('Expected a non-empty git ls-files -z inventory.');
  }
  return new Set(paths);
}

function checkFolders(stack, paths, root) {
  const counts = new Map();
  const findings = new Set();
  paths.forEach(path => {
    const folders = path.split('/');
    const file = folders.pop();
    let folder = '';
    for (const segment of folders) {
      const name = segment.toLowerCase();
      if (stack.excluded.has(name) || (folder === '' && segment === stack.outputTree)) return;
      const nestedShared = folder !== '' && name === 'shared';
      folder = folder ? `${folder}/${segment}` : segment;
      if (stack.banned.has(name) || nestedShared) {
        findings.add(`${posix.join(root, folder)}: catch-all: Name this folder for the concept it owns.`);
      }
    }
    if (stack.source(file)) counts.set(folder, (counts.get(folder) ?? 0) + 1);
  });

  for (const [folder, count] of counts) {
    if (count > limit) {
      findings.add(`${posix.join(root, folder)}: folder-size: ${count} source files (limit ${limit}). Split by concept.`);
    }
  }
  return [...findings].sort();
}

function main(args) {
  const [name, directory, option, sourceRoot] = args;
  const stack = stacks.get(name);
  const explicitRoot = args.length === 4 && directory !== '-' && option === '--source-root' && Boolean(sourceRoot);
  if (!stack || !directory || (args.length !== 2 && !explicitRoot)) {
    const command = basename(process.argv[1]) === 'check-structure.mjs'
      ? 'node lint/structure/check-structure.mjs'
      : 'dydo-check-structure';
    console.error(`Usage: ${command} <backend|frontend> <directory> [--source-root <directory>]`);
    console.error('The source root defaults to the Git worktree. Use - for source-relative git ls-files -z input.');
    return 2;
  }

  const listing = directory === '-' ? readFileSync(0, 'utf8') : directoryListing(directory, sourceRoot);
  const findings = checkFolders(stack, trackedPaths(listing), (sourceRoot ?? '').split(sep).join('/'));
  for (const finding of findings) console.error(finding);
  return findings.length ? 1 : 0;
}

try {
  process.exitCode = main(process.argv.slice(2));
} catch (error) {
  console.error(`check-structure: ${error.message}`);
  process.exitCode = 2;
}
