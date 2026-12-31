#!/usr/bin/env node

import { lstat, mkdir, readdir, readlink, realpath, rm, symlink } from "node:fs/promises";
import path from "node:path";
import { fileURLToPath } from "node:url";

function parseRoot(argv) {
  if (argv.length === 0) return { root: path.dirname(fileURLToPath(import.meta.url)), selected: false };
  if (![2, 4].includes(argv.length) || argv[0] !== "--root" || !argv[1] ||
      argv.length === 4 && (argv[2] !== "--skill" || argv[3] !== "statechart"))
    throw new Error("usage: setup-skills.mjs [--root <existing-directory>] [--skill statechart]");
  return { root: path.resolve(argv[1]), selected: argv.length === 4 };
}

const { root, selected } = parseRoot(process.argv.slice(2));
const canonicalRoot = path.join(root, "skills");
const hostRoots = [path.join(root, ".claude", "skills"), path.join(root, ".agents", "skills")];

async function existing(pathname) {
  try {
    return await lstat(pathname);
  } catch (error) {
    if (error.code === "ENOENT") return null;
    throw error;
  }
}

async function sameDirectory(left, right) {
  try {
    return path.normalize(await realpath(left)) === path.normalize(await realpath(right));
  } catch (error) {
    if (error.code === "ENOENT") return false;
    throw error;
  }
}

async function rawLinkTarget(linkPath) {
  const raw = await readlink(linkPath);
  return path.isAbsolute(raw) ? raw : path.resolve(path.dirname(linkPath), raw);
}

function underCanonicalRoot(candidate) {
  const relative = path.relative(canonicalRoot, candidate);
  return relative === "" || (!relative.startsWith("..") && !path.isAbsolute(relative));
}

async function walkCategory(categoryRoot, skills, seen) {
  const entries = (await readdir(categoryRoot, { withFileTypes: true }))
    .filter((entry) => entry.isDirectory())
    .sort((left, right) => left.name.localeCompare(right.name));
  const category = path.relative(canonicalRoot, categoryRoot).split(path.sep).join("/");
  const before = skills.length;
  const empty = [];
  for (const entry of entries) {
    const source = path.join(categoryRoot, entry.name);
    if (!(await existing(path.join(source, "SKILL.md")))?.isFile()) {
      empty.push(...(await walkCategory(source, skills, seen)));
      continue;
    }
    if (seen.has(entry.name)) throw new Error(`Duplicate skill name across categories: ${entry.name} (${seen.get(entry.name)} and ${category})`);
    seen.set(entry.name, category);
    skills.push({ name: entry.name, source });
  }
  return skills.length === before ? [categoryRoot] : empty;
}

async function canonicalSkills() {
  const rootEntry = await existing(canonicalRoot);
  if (!rootEntry?.isDirectory()) throw new Error(`Missing canonical skill directory: ${canonicalRoot}`);
  if (selected) {
    const source = path.join(canonicalRoot, "engineering", "statechart");
    if (!(await existing(path.join(source, "SKILL.md")))?.isFile()) throw new Error(`Missing canonical statechart skill: ${source}`);
    return [{ name: "statechart", source }];
  }

  const skills = [];
  const empty = await walkCategory(canonicalRoot, skills, new Map());
  if (empty.length > 0)
    throw new Error(`No canonical skills found in ${empty.join(", ")}. Nothing was linked. When an update removes or moves a skill, ` +
      "local files that Git does not track keep its old folder. Look at what is left there, move what you need out of skills/, remove the folder and run this again.");
  return skills.sort((left, right) => left.name.localeCompare(right.name));
}

async function planProjections(skills) {
  const planned = [];
  const stale = [];
  for (const hostRoot of hostRoots) {
    const hostEntry = await existing(hostRoot);
    if (hostEntry && !hostEntry.isDirectory()) throw new Error(`Host skill root is not a directory: ${hostRoot}`);

    for (const skill of skills) {
      const target = path.join(hostRoot, skill.name);
      const targetEntry = await existing(target);
      if (!targetEntry) {
        planned.push({ ...skill, hostRoot, target });
        continue;
      }
      if (targetEntry.isSymbolicLink()) {
        if (await sameDirectory(target, skill.source)) continue;
        if (underCanonicalRoot(await rawLinkTarget(target))) {
          stale.push(target);
          planned.push({ ...skill, hostRoot, target });
          continue;
        }
      }
      throw new Error(`Refusing to replace human-owned or conflicting path: ${target}`);
    }
  }
  return { planned, stale };
}

async function deadLinks(skills) {
  const dead = [];
  for (const hostRoot of hostRoots) {
    if (!(await existing(hostRoot))) continue;
    for (const entry of await readdir(hostRoot, { withFileTypes: true })) {
      const target = path.join(hostRoot, entry.name);
      if (!entry.isSymbolicLink() || skills.some((skill) => skill.name === entry.name)) continue;
      if (!underCanonicalRoot(await rawLinkTarget(target))) continue;
      const reaches = await Promise.all(skills.map((skill) => sameDirectory(target, skill.source)));
      if (!reaches.includes(true)) dead.push(target);
    }
  }
  return dead;
}

if (!(await existing(root))?.isDirectory()) throw new Error(`Root is not a directory: ${root}`);

const skills = await canonicalSkills();
const { planned, stale } = await planProjections(skills);
const dead = selected ? [] : await deadLinks(skills);

for (const target of [...stale, ...dead]) {
  await rm(target, { force: true });
}

for (const projection of planned) {
  await mkdir(projection.hostRoot, { recursive: true });
  const linkTarget = process.platform === "win32"
    ? projection.source
    : path.relative(path.dirname(projection.target), projection.source);
  await symlink(linkTarget, projection.target, process.platform === "win32" ? "junction" : "dir");
}

console.log(`Canonical skills ready: ${skills.length} skills, ${planned.length} projections created, ${dead.length} links to deleted skills removed.`);
