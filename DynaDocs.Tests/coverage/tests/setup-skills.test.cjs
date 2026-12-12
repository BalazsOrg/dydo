const assert = require('node:assert/strict');
const fs = require('node:fs');
const os = require('node:os');
const path = require('node:path');
const { test } = require('node:test');
const { spawnSync } = require('node:child_process');

const repoRoot = path.resolve(__dirname, '..', '..', '..');
const script = path.join(repoRoot, 'setup-skills.mjs');
const hostRoots = ['.claude', '.agents'];

function writeSkill(root, category, name) {
  const skillDir = path.join(root, 'skills', category, name);
  fs.mkdirSync(skillDir, { recursive: true });
  fs.writeFileSync(path.join(skillDir, 'SKILL.md'), `---\nname: ${name}\ndescription: fixture\n---\nbody\n`);
}

function runSetup(root) {
  return spawnSync(process.execPath, [script, '--root', root], { cwd: os.tmpdir(), encoding: 'utf8', timeout: 10000 });
}

function inRoot(callback) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), 'dydo-setup-skills-'));
  try {
    callback(root);
  } finally {
    fs.rmSync(root, { recursive: true, force: true });
  }
}

// Every entry under both host roots: its kind, its raw link text, its inode, and a file's bytes.
function snapshot(root) {
  const entries = {};
  for (const host of hostRoots) {
    const hostSkills = path.join(root, host, 'skills');
    if (!fs.existsSync(hostSkills)) continue;
    for (const name of fs.readdirSync(hostSkills).sort()) {
      const target = path.join(hostSkills, name);
      const stats = fs.lstatSync(target);
      entries[`${host}/${name}`] = stats.isSymbolicLink()
        ? { link: fs.readlinkSync(target), ino: stats.ino }
        : { directory: fs.readdirSync(target).map((file) => [file, fs.readFileSync(path.join(target, file), 'utf8')]) };
    }
  }
  return entries;
}

// Job: contract: README "Adopting the skills" step 3, every skill linked flat into both host roots (DYD-219)
test('both host roots link every skill flat, whatever category depth holds it', () => {
  inRoot((root) => {
    const skills = { alpha: 'engineering', beta: 'productivity', gamma: 'roles/officers' };
    for (const [name, category] of Object.entries(skills)) writeSkill(root, category, name);

    const result = runSetup(root);

    assert.equal(result.status, 0, result.stderr);
    for (const host of hostRoots) {
      const hostSkills = path.join(root, host, 'skills');
      assert.deepEqual(fs.readdirSync(hostSkills).sort(), Object.keys(skills));
      for (const [name, category] of Object.entries(skills))
        assert.equal(fs.realpathSync(path.join(hostSkills, name)), fs.realpathSync(path.join(root, 'skills', category, name)));
    }
  });
});

// Job: contract: README "Adopting the skills", the script is safe to rerun
test('a rerun exits zero and leaves every link exactly as it was', () => {
  inRoot((root) => {
    writeSkill(root, 'engineering', 'alpha');
    writeSkill(root, 'roles/officers', 'beta');
    assert.equal(runSetup(root).status, 0);
    const before = snapshot(root);

    const rerun = runSetup(root);

    assert.equal(rerun.status, 0, rerun.stderr);
    assert.deepEqual(snapshot(root), before);
  });
});

// Job: trap: README "Adopting the skills", it checks its whole plan before creating anything and
// never replaces host configuration or unrelated skills (DYD-91, DYD-225)
for (const [kind, occupy] of [
  ['a human-owned directory', (root, target) => {
    fs.mkdirSync(target, { recursive: true });
    fs.writeFileSync(path.join(target, 'human-owned.txt'), 'do not touch');
  }],
  ['a link elsewhere in the project', (root, target) => {
    fs.mkdirSync(path.join(root, 'elsewhere'));
    fs.symlinkSync(path.join(root, 'elsewhere'), target, 'junction');
  }],
  ['a foreign link outside the project', (root, target) => {
    fs.symlinkSync(os.tmpdir(), target, 'junction');
  }],
]) {
  test(`a collision with ${kind} is refused and both host roots stay unchanged`, () => {
    inRoot((root) => {
      writeSkill(root, 'engineering', 'alpha');
      writeSkill(root, 'engineering', 'beta');
      fs.mkdirSync(path.join(root, '.agents', 'skills'), { recursive: true });
      occupy(root, path.join(root, '.agents', 'skills', 'beta'));
      const before = snapshot(root);

      const result = runSetup(root);

      assert.notEqual(result.status, 0);
      assert.deepEqual(snapshot(root), before);
    });
  });
}

const { problems } = require('../skill_invocation.cjs');
const CLAUDE_ONLY = 'retro: SKILL.md sets disable-model-invocation: true, but agents/openai.yaml does not set allow_implicit_invocation: false';
const CODEX_ONLY = 'retro: agents/openai.yaml sets allow_implicit_invocation: false, but SKILL.md does not set disable-model-invocation: true';

// A skills/ folder with one skill, retro, its header flag line (or none) and its openai.yaml (or none).
function invocationProblems(flag, openAiYaml) {
  const skills = fs.mkdtempSync(path.join(os.tmpdir(), 'dydo-invocation-'));
  try {
    fs.mkdirSync(path.join(skills, 'retro', 'agents'), { recursive: true });
    fs.writeFileSync(path.join(skills, 'retro', 'SKILL.md'),
      `---\r\nname: retro\r\ndescription: "Retro: read the papercuts # all of them"\r\n${flag ? flag + '\r\n' : ''}---\r\n\r\ndisable-model-invocation: true in prose is no switch\r\n`);
    if (openAiYaml) fs.writeFileSync(path.join(skills, 'retro', 'agents', 'openai.yaml'), openAiYaml);
    return problems(skills);
  } finally {
    fs.rmSync(skills, { recursive: true, force: true });
  }
}

// Job: contract: DYD-2460 every canonical skill on this tree sets both invocation switches, or neither
test('every canonical skill pairs its Claude and Codex invocation switches', () => {
  assert.deepEqual(problems(path.join(repoRoot, 'skills')), []);
});

// Job: contract: DYD-2460 a matched pair passes, in block or flow form, with comments and other metadata
for (const [form, flag, yaml] of [
  ['block', 'disable-model-invocation: true', 'interface:\n  display_name: "Retro"\npolicy:\n  allow_implicit_invocation: false\n'],
  ['flow with comments', 'disable-model-invocation: true # user only', 'policy: {allow_implicit_invocation: false} # explicit only\n'],
  ['commented block', 'disable-model-invocation:   True', '# Codex\npolicy:  # host policy\n  # explicit only\n  allow_implicit_invocation: FALSE  # really\n'],
  ['neither switch', null, 'policy:\n  allow_implicit_invocation: true\n'],
  ['no openai.yaml and no flag', null, null],
]) {
  test(`a matched pair passes: ${form}`, () => {
    assert.deepEqual(invocationProblems(flag, yaml), []);
  });
}

// Job: trap: DYD-1547 r1 B1, DYD-2507, DYD-2510 one switch without the other passed, also when a comment or
// flow mapping hid it; each is named by its skill in either direction
for (const [form, flag, yaml, problem] of [
  ['Claude flag, no openai.yaml', 'disable-model-invocation: true', null, CLAUDE_ONLY],
  ['Claude flag with a comment, Codex allows', 'disable-model-invocation: true # user only', 'policy:\n  allow_implicit_invocation: true\n', CLAUDE_ONLY],
  ['Codex block, no flag', null, 'policy:\n  allow_implicit_invocation: false\n', CODEX_ONLY],
  ['Codex flow with a comment, no flag', null, 'policy: {allow_implicit_invocation: false} # explicit only\n', CODEX_ONLY],
]) {
  test(`one switch without the other fails by name: ${form}`, () => {
    assert.deepEqual(invocationProblems(flag, yaml), [problem]);
  });
}

// Job: contract: DYD-2460 a switch written in a form the check does not read fails closed, named apart
// from a mismatch, with the construct and a supported form
for (const [construct, flag, yaml, file, shown] of [
  ['a quoted value', 'disable-model-invocation: "true"', null, 'SKILL.md', 'the value `"true"`'],
  ['a quoted key', '"disable-model-invocation": true', null, 'SKILL.md', '`"disable-model-invocation": true`'],
  ['an alias', null, 'policy: *defaults\n', 'agents/openai.yaml', '`policy: *defaults`'],
  ['a nested flow mapping', null, 'policy: {allow_implicit_invocation: {value: false}}\n', 'agents/openai.yaml', '`policy: {allow_implicit_invocation: {value: false}}`'],
  ['a merge key', null, 'policy:\n  <<: *defaults\n', 'agents/openai.yaml', '`<<: *defaults` under `policy:`'],
  ['a quoted policy key', null, '"policy":\n  allow_implicit_invocation: false\n', 'agents/openai.yaml', '`"policy":`'],
]) {
  test(`an unreadable switch fails closed: ${construct}`, () => {
    const [found, ...rest] = invocationProblems(flag, yaml);
    assert.deepEqual(rest, []);
    assert.match(found, new RegExp(`^retro: ${file.replace('.', '\\.')}'s invocation (?:switch|policy) is unreadable: `));
    assert.ok(found.includes(shown), found);
    assert.match(found, /Write it as `/);
  });
}
