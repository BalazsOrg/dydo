'use strict';
const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { test } = require('node:test');
const { spawnSync } = require('node:child_process');

const repository = path.resolve(__dirname, '..', '..', '..');
const shipped = path.join(repository, 'setup-skills.mjs');
const HOSTS = ['.claude/skills', '.agents/skills'];

// The temp folder's real path, refused when it resolves to the filesystem root, before anything is allocated.
function scratchRoot() {
  const real = fs.realpathSync(os.tmpdir());
  if (path.dirname(real) === real) throw new Error(`the temp folder resolves to the filesystem root ${real}; run the tests with a TMPDIR that is a real folder`);
  return real;
}

function scratch(t, prefix) {
  const folder = fs.mkdtempSync(path.join(scratchRoot(), prefix));
  t.after(() => fs.rmSync(folder, { recursive: true, force: true }));
  return folder;
}

// An adopter's project: the script copied into its root beside `skills/`, as the README's archive step leaves it.
function project(t) {
  const root = path.join(scratch(t, 'dydo-setup-skills-'), 'project');
  fs.mkdirSync(root);
  fs.copyFileSync(shipped, path.join(root, 'setup-skills.mjs'));
  return root;
}

function realFolder(folder) {
  try {
    return fs.statSync(folder).isDirectory() ? fs.realpathSync(folder) : null;
  } catch {
    return null;
  }
}

// Node copies NODE_V8_COVERAGE into a child's environment unless the key is given. A coverage campaign's existing
// dump folder whose real path lies inside the facade's real artifact root is kept, as that real path; any other,
// a link out of the artifact root included, becomes the fixture's own scratch folder.
function coverageDumps(root) {
  const artifacts = realFolder(path.join(repository, 'DynaDocs.Tests', 'coverage', 'results'));
  const inherited = process.env.NODE_V8_COVERAGE && realFolder(process.env.NODE_V8_COVERAGE);
  const inside = artifacts && inherited && inherited.startsWith(artifacts + path.sep);
  return inside ? inherited : path.join(path.dirname(root), 'v8');
}

function skill(root, folder) {
  const source = path.join(root, 'skills', ...folder.split('/'));
  fs.mkdirSync(source, { recursive: true });
  fs.writeFileSync(path.join(source, 'SKILL.md'), `---\nname: ${path.basename(source)}\ndescription: fixture\n---\n`);
  return source;
}

// `node setup-skills.mjs` from the project root, with nothing of the caller's environment.
function setup(root) {
  const env = { NODE_V8_COVERAGE: coverageDumps(root) };
  if (process.platform === 'win32') env.SystemRoot = process.env.SystemRoot;
  return spawnSync(process.execPath, ['setup-skills.mjs'], { cwd: root, env, encoding: 'utf8', timeout: 20000 });
}

function linked(root, host, name) {
  const entry = path.join(root, host, name);
  assert.ok(fs.lstatSync(entry).isSymbolicLink(), `${host}/${name} is a link, never a copy`);
  return fs.realpathSync(entry);
}

// Every entry under the project, links unfollowed: a file's bytes, a link's text and inode, a folder's kind.
function snapshot(root) {
  const entries = {};
  const visit = (folder) => {
    for (const name of fs.readdirSync(folder).sort()) {
      const entry = path.join(folder, name);
      // A link deleted and made again can reuse its inode number at once, never its change time.
      const stats = fs.lstatSync(entry, { bigint: true });
      const key = path.relative(root, entry);
      if (stats.isSymbolicLink()) entries[key] = `link ${fs.readlinkSync(entry)} ${stats.ino} ${stats.ctimeNs}`;
      else if (stats.isDirectory()) { entries[key] = 'folder'; visit(entry); }
      else entries[key] = `file ${fs.readFileSync(entry, 'base64')}`;
    }
  };
  visit(root);
  return entries;
}

function succeeds(root) {
  const result = setup(root);
  assert.equal(result.status, 0, result.stdout + result.stderr);
}

test('contract: README "Adopting the skills" step 3 and about-dynadocs §2, every skill linked flat into both host roots, found by the walk rule (a folder holding SKILL.md is a skill, any other folder a category, at any depth) | every skill is linked flat into both host roots, however deep its category', (t) => {
  const root = project(t);
  const skills = {
    alpha: skill(root, 'engineering/alpha'),
    beta: skill(root, 'roles/officers/beta'),
    gamma: skill(root, 'deep/er/still/gamma'),
  };
  skill(root, 'engineering/alpha/resources/inner');

  succeeds(root);

  for (const host of HOSTS) {
    assert.deepEqual(fs.readdirSync(path.join(root, host)).sort(), ['alpha', 'beta', 'gamma']);
    for (const [name, source] of Object.entries(skills)) assert.equal(linked(root, host, name), source);
  }
});

test('contract: README "Adopting the skills", the script always creates both host roots | a project wired for one host gets the other host root too', (t) => {
  const root = project(t);
  const source = skill(root, 'engineering/alpha');
  succeeds(root);
  fs.rmSync(path.join(root, '.claude'), { recursive: true });

  succeeds(root);

  for (const host of HOSTS) assert.equal(linked(root, host, 'alpha'), source);
});

test('contract: README "Adopting the skills", the script is safe to rerun | a rerun exits zero and changes nothing', (t) => {
  const root = project(t);
  skill(root, 'engineering/alpha');
  skill(root, 'roles/officers/beta');
  succeeds(root);
  const before = snapshot(root);

  succeeds(root);

  assert.deepEqual(snapshot(root), before);
});

// Each collision takes only the fixture inputs it needs; the link out of the project points at a sibling of the
// project inside the same scratch folder, so nothing is allocated beside it.
const collisions = [
  ['a folder of the human\'s', ({ target }) => {
    fs.mkdirSync(target, { recursive: true });
    fs.writeFileSync(path.join(target, 'notes.md'), 'mine');
  }],
  ['a file', ({ target }) => {
    fs.mkdirSync(path.dirname(target), { recursive: true });
    fs.writeFileSync(target, 'mine');
  }],
  ['a link to a folder of the project outside skills/', ({ root, target }) => {
    fs.mkdirSync(path.join(root, 'elsewhere'));
    fs.mkdirSync(path.dirname(target), { recursive: true });
    fs.symlinkSync(path.join(root, 'elsewhere'), target, 'junction');
  }],
  ['a link out of the project', ({ root, target }) => {
    const outside = path.join(path.dirname(root), 'outside');
    fs.mkdirSync(outside);
    fs.mkdirSync(path.dirname(target), { recursive: true });
    fs.symlinkSync(outside, target, 'junction');
  }],
];

for (const [kind, occupy] of collisions) {
  test(`contract: README "Adopting the skills", the script checks its whole plan before creating anything, stops at the first collision it names, and never replaces host configuration or unrelated skills | a skill's place held by ${kind} stops the run before anything is created`, (t) => {
    const root = project(t);
    skill(root, 'engineering/alpha');
    skill(root, 'engineering/beta');
    const target = path.join(root, '.agents', 'skills', 'beta');
    occupy({ root, target });
    const before = snapshot(root);

    const result = setup(root);

    assert.notEqual(result.status, 0);
    assert.ok(result.stderr.includes(target), `the refusal names ${target}:\n${result.stderr}`);
    assert.deepEqual(snapshot(root), before);
  });
}

test('contract: README "Adopting the skills", the script never replaces host configuration | a host root that is not a folder stops the run before anything is created', (t) => {
  const root = project(t);
  skill(root, 'engineering/alpha');
  fs.mkdirSync(path.join(root, '.agents'));
  fs.writeFileSync(path.join(root, '.agents', 'skills'), 'host configuration');
  const before = snapshot(root);

  const result = setup(root);

  assert.notEqual(result.status, 0);
  assert.ok(result.stderr.includes(path.join(root, '.agents', 'skills')), result.stderr);
  assert.deepEqual(snapshot(root), before);
});

test('contract: README "Adopting the skills" and update-dydo\'s Prove step, the script leaves every entry it did not make alone: a project\'s own skill folder, a link out of skills/ and a file beside the links | entries the script did not make survive a run byte for byte', (t) => {
  const root = project(t);
  skill(root, 'engineering/alpha');
  fs.mkdirSync(path.join(root, '.claude', 'skills', 'own-skill'), { recursive: true });
  fs.writeFileSync(path.join(root, '.claude', 'skills', 'own-skill', 'SKILL.md'), 'own');
  fs.mkdirSync(path.join(root, '.agents', 'skills'), { recursive: true });
  fs.mkdirSync(path.join(root, 'tools'));
  fs.symlinkSync(path.join(root, 'tools'), path.join(root, '.agents', 'skills', 'tools'), 'junction');
  fs.writeFileSync(path.join(root, '.agents', 'skills', 'README'), 'host file');
  const theirs = (entries) => Object.fromEntries(Object.entries(entries).filter(([key]) => !key.endsWith('alpha')));
  const before = theirs(snapshot(root));

  succeeds(root);

  assert.deepEqual(theirs(snapshot(root)), before);
  for (const host of HOSTS) linked(root, host, 'alpha');
});

test('contract: update-dydo\'s Prove step, after a skill sync every link the script made resolves to a current skill\'s folder: a skill moved to another category is relinked there | a skill moved to another category is relinked to its new folder', (t) => {
  const root = project(t);
  const old = skill(root, 'engineering/alpha');
  skill(root, 'engineering/beta');
  succeeds(root);
  fs.rmSync(old, { recursive: true });
  const moved = skill(root, 'productivity/alpha');

  succeeds(root);

  for (const host of HOSTS) assert.equal(linked(root, host, 'alpha'), moved);
});

test('contract: skill-mechanics Distribution, after a skill sync links to deleted skills are gone | the link of a deleted skill is removed and every other link stays', (t) => {
  const root = project(t);
  const kept = skill(root, 'engineering/alpha');
  skill(root, 'retired/beta');
  succeeds(root);
  fs.rmSync(path.join(root, 'skills', 'retired'), { recursive: true });

  succeeds(root);

  for (const host of HOSTS) {
    assert.deepEqual(fs.readdirSync(path.join(root, host)), ['alpha']);
    assert.equal(linked(root, host, 'alpha'), kept);
  }
});

test('trap: DYD-4832, a local file that kept a retired skill\'s folder stopped the run without a word on the cause | every folder without a skill is named once, with the way out, and nothing is linked', (t) => {
  const root = project(t);
  skill(root, 'engineering/alpha');
  const leftovers = ['roles/officers/admiral/resources', 'engineering/old/scripts/node_modules/package'].map((folder) => path.join(root, 'skills', ...folder.split('/')));
  for (const folder of leftovers) {
    fs.mkdirSync(folder, { recursive: true });
    fs.writeFileSync(path.join(folder, '.DS_Store'), 'local');
  }
  const before = snapshot(root);

  const result = setup(root);

  assert.notEqual(result.status, 0);
  const named = ['engineering/old', 'roles'].map((folder) => path.join(root, 'skills', ...folder.split('/'))).join(', ');
  assert.ok(result.stderr.includes(`No canonical skills found in ${named}. Nothing was linked.`), result.stderr);
  assert.match(result.stderr, /move what you need out of skills\/, remove the folder and run this again/);
  assert.deepEqual(snapshot(root), before);
});
