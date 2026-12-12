'use strict';
// A skill only the user may start needs two switches: `disable-model-invocation: true` in its SKILL.md
// header for Claude, and `allow_implicit_invocation: false` under `policy:` in agents/openai.yaml for
// Codex (DYD-2460). This repo-only check reads both switches of every canonical skill and reports a
// skill that sets one without the other. It reads only the forms below; a switch written any other way
// is reported as unreadable, never guessed, so no YAML construct can hide one.
const fs = require('node:fs');
const path = require('node:path');

const CLAUDE_KEY = 'disable-model-invocation';
const CODEX_KEY = 'allow_implicit_invocation';
const CLAUDE_FORM = `\`${CLAUDE_KEY}: true\` on its own line in the SKILL.md header`;
const CODEX_FORM = `\`policy:\` then an indented \`${CODEX_KEY}: false\`, or \`policy: {${CODEX_KEY}: false}\``;
const TRUE = new Set(['true', 'True', 'TRUE']);
const FALSE = new Set(['false', 'False', 'FALSE']);
const PLAIN_KEY = /^([A-Za-z_][\w-]*)[ \t]*:(?:[ \t]+(.*))?$/u;

// setup-skills.mjs's walk rule: a folder holding SKILL.md is a skill, and its subfolders are never
// walked; any other folder under skills/ is a category, walked at any depth.
function canonicalSkills(folder, found = []) {
  const children = fs.readdirSync(folder, { withFileTypes: true })
    .filter((entry) => entry.isDirectory())
    .map((entry) => path.join(folder, entry.name))
    .sort();
  for (const child of children) {
    const skill = fs.lstatSync(path.join(child, 'SKILL.md'), { throwIfNoEntry: false });
    if (skill?.isFile()) found.push(child);
    else canonicalSkills(child, found);
  }
  return found;
}

// A line without its comment: a # that opens the line or follows a space or tab, outside quotes.
function withoutComment(line) {
  let quote = null;
  for (let i = 0; i < line.length; i += 1) {
    const char = line[i];
    if (quote) quote = char === quote ? null : quote;
    else if (char === '"' || char === "'") quote = char;
    else if (char === '#' && (i === 0 || /[ \t]/u.test(line[i - 1]))) return line.slice(0, i);
  }
  return line;
}

function lines(text) {
  return text.replace(/^﻿/u, '').split(/\r?\n/u).map((line) => withoutComment(line).trimEnd());
}

// Whether text names the key where a key stands: bare, quoted, or inside a flow mapping.
function namesKey(text, key) {
  return new RegExp(`(?:^|[\\s{,"'?])${key}["']?\\s*:`, 'u').test(text);
}

function unreadable(construct) {
  return { state: 'unreadable', construct };
}

function bool(value, on) {
  if ((on ? TRUE : FALSE).has(value)) return { state: 'on' };
  if ((on ? FALSE : TRUE).has(value)) return { state: 'off' };
  return unreadable(`the value \`${value ?? ''}\``);
}

// Claude's switch: a top-level line of the SKILL.md header. Other header keys and the body are ignored.
function claudeSwitch(skill) {
  const all = lines(fs.readFileSync(path.join(skill, 'SKILL.md'), 'utf8'));
  const end = all.indexOf('---', 1);
  if (all[0] !== '---' || end < 0) return { state: 'off' };
  let found = null;
  for (const line of all.slice(1, end)) {
    const entry = PLAIN_KEY.exec(line);
    if (entry?.[1] === CLAUDE_KEY) {
      if (found) return unreadable(`\`${CLAUDE_KEY}\` set twice`);
      found = bool(entry[2], true);
    } else if (!entry && namesKey(line, CLAUDE_KEY)) {
      return unreadable(`\`${line.trim()}\``);
    }
  }
  return found ?? { state: 'off' };
}

// One-line flow mapping of plain scalars: {a: b, c: d}. Anything richer is not read.
function flowEntries(value) {
  const inner = /^\{([^{}[\]"'&*!|>]*)\}$/u.exec(value)?.[1];
  if (inner === undefined) return null;
  const entries = [];
  for (const part of inner.split(',').map((item) => item.trim()).filter(Boolean)) {
    const entry = PLAIN_KEY.exec(part);
    if (!entry) return null;
    entries.push([entry[1], entry[2]]);
  }
  return entries;
}

function codexFromEntries(entries) {
  const values = entries.filter(([key]) => key === CODEX_KEY);
  if (values.length > 1) return unreadable(`\`${CODEX_KEY}\` set twice`);
  return values.length ? bool(values[0][1], false) : { state: 'off' };
}

// Codex's switch: `policy:` at the top level, as a block of plain `key: value` lines or a flow mapping.
function codexSwitch(skill) {
  const file = path.join(skill, 'agents', 'openai.yaml');
  if (!fs.existsSync(file)) return { state: 'off' };
  const all = lines(fs.readFileSync(file, 'utf8'));
  let result = { state: 'off' };
  let policies = 0;
  for (let i = 0; i < all.length; i += 1) {
    const entry = all[i].startsWith(' ') ? null : PLAIN_KEY.exec(all[i]);
    if (entry?.[1] !== 'policy') {
      const topLevel = !all[i].startsWith(' ');
      if (topLevel && !entry && namesKey(all[i], 'policy')) return unreadable(`\`${all[i].trim()}\``);
      if (topLevel && namesKey(all[i], CODEX_KEY)) return unreadable(`\`${all[i].trim()}\` outside \`policy:\``);
      continue;
    }
    policies += 1;
    if (policies > 1) return unreadable('`policy:` set twice');
    if (entry[2] !== undefined && entry[2] !== '') {
      const entries = flowEntries(entry[2]);
      if (!entries) return unreadable(`\`policy: ${entry[2]}\``);
      result = codexFromEntries(entries);
      continue;
    }
    const block = [];
    for (i += 1; i < all.length && (all[i] === '' || all[i].startsWith(' ')); i += 1) {
      if (all[i] === '') continue;
      const child = PLAIN_KEY.exec(all[i].trimStart());
      const indent = all[i].length - all[i].trimStart().length;
      if (!child || (block.length && indent !== block[0].indent)) {
        if (namesKey(all[i], CODEX_KEY) || !child) return unreadable(`\`${all[i].trim()}\` under \`policy:\``);
        continue;
      }
      block.push({ indent, key: child[1], value: child[2] });
    }
    i -= 1;
    result = codexFromEntries(block.map(({ key, value }) => [key, value]));
  }
  return result;
}

function problems(skillsRoot) {
  const found = [];
  for (const skill of canonicalSkills(skillsRoot)) {
    const name = path.relative(skillsRoot, skill).split(path.sep).join('/');
    const claude = claudeSwitch(skill);
    const codex = codexSwitch(skill);
    if (claude.state === 'unreadable')
      found.push(`${name}: SKILL.md's invocation switch is unreadable: ${claude.construct}. Write it as ${CLAUDE_FORM}.`);
    if (codex.state === 'unreadable')
      found.push(`${name}: agents/openai.yaml's invocation policy is unreadable: ${codex.construct}. Write it as ${CODEX_FORM}.`);
    if (claude.state === 'unreadable' || codex.state === 'unreadable' || claude.state === codex.state) continue;
    found.push(claude.state === 'on'
      ? `${name}: SKILL.md sets ${CLAUDE_KEY}: true, but agents/openai.yaml does not set ${CODEX_KEY}: false`
      : `${name}: agents/openai.yaml sets ${CODEX_KEY}: false, but SKILL.md does not set ${CLAUDE_KEY}: true`);
  }
  return found;
}

function main(args = process.argv.slice(2)) {
  const skillsRoot = path.resolve(args[0] ?? path.join(__dirname, '..', '..', 'skills'));
  const found = problems(skillsRoot);
  if (found.length) {
    process.stderr.write('A user-only skill needs both switches, readable, or neither:\n' + found.join('\n') + '\n');
    return 1;
  }
  process.stdout.write(`${canonicalSkills(skillsRoot).length} skills: every invocation switch is paired.\n`);
  return 0;
}

module.exports = { problems };
if (require.main === module) process.exitCode = main();
