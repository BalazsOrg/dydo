"""Collect a library's files: one node per SKILL.md, per markdown resource beside it, per agent, and per
root context file. Paths are repo-relative and rooted at "/"; nothing here reads the disk."""
import posixpath
import re
from pathlib import PurePosixPath

from .sources import ROOT_CONTEXT

ROOT = PurePosixPath("/")


def frontmatter(text):
    """The flat YAML frontmatter keys a skill uses; folded and literal blocks are joined into one line."""
    fm = {}
    m = re.match(r"^---\n(.*?)\n---\n", text, re.S)
    if not m:
        return fm
    lines = m.group(1).split("\n")
    i = 0
    while i < len(lines):
        mm = re.match(r"^([A-Za-z_-]+):\s*(.*)$", lines[i])
        i += 1
        if not mm:
            continue
        k, v = mm.group(1), mm.group(2).strip()
        if v in (">", "|", ">-", "|-", ""):
            buf = []
            while i < len(lines) and (lines[i].startswith(" ") or lines[i] == ""):
                buf.append(lines[i].strip())
                i += 1
            fm[k] = " ".join(b for b in buf if b)
            continue
        if len(v) >= 2 and v[0] == v[-1] and v[0] in "\"'":
            v = v[1:-1]
        fm[k] = v
    return fm


def _node(nid, path, skilldir, rel, kind, text, name):
    return dict(id=nid, path=str(path), skilldir=str(skilldir), rel=str(rel), kind=kind,
                text=text, fm=frontmatter(text), name=name, skill=name)


def _owned(paths, skill_dirs):
    """Each markdown file under a skill folder, by the deepest skill folder holding it; scripts/ is skipped."""
    files = {}
    for p in sorted(paths):
        owners = [d for d in skill_dirs if p.is_relative_to(d)]
        if owners:
            sd = max(owners, key=lambda d: len(d.parts))
            if "scripts" not in p.relative_to(sd).parts:
                files[p] = sd
    return files


def _root_context(tree, nodes):
    """The repository root's AGENTS.md and CLAUDE.md, one node each. A symlink from one to the other
    is the same file, drawn once and described as such."""
    for name in ROOT_CONTEXT:
        if name in tree.files:
            nodes[name] = _node(name, ROOT / name, ROOT, name, "root", tree.files[name], name)
            nodes[name]["fm"].setdefault("description", "Root context file at the repository root.")
    for name, target in sorted(tree.links.items()):
        target = posixpath.normpath(target)
        if target in ROOT_CONTEXT and target in nodes:
            nodes[target]["fm"]["description"] = f"Root context file; {name} is a symlink to it."


def collect(lib, tree):
    """Return (base, nodes by id, skill name -> node id) for lib's files in tree."""
    base = ROOT / lib.sub
    paths = {ROOT / rel: text for rel, text in tree.files.items()}
    skill_dirs = sorted({p.parent for p in paths if p.name == "SKILL.md"})
    nodes, skills = {}, {}
    for p, sd in _owned(paths, skill_dirs).items():
        rel = p.relative_to(sd)
        nid = str(p.relative_to(base))
        if str(rel) == "SKILL.md":
            nodes[nid] = _node(nid, p, sd, rel, "skill", paths[p], None)
            name = nodes[nid]["fm"].get("name") or sd.name
            nodes[nid].update(name=name, skill=name)
            skills[name] = nid
            skills.setdefault(sd.name, nid)
        else:
            nodes[nid] = _node(nid, p, sd, rel, "resource", paths[p], None)
    for n in nodes.values():
        if n["kind"] == "resource":
            owner = skills.get(PurePosixPath(n["skilldir"]).name)
            sname = nodes[owner]["name"] if owner else PurePosixPath(n["skilldir"]).name
            n["name"] = f"{sname} / {n['rel']}"
            n["skill"] = sname
    if "agents" in lib.dirs:
        for p in sorted(p for p in paths if p.parent == base / "agents"):
            nid = str(p.relative_to(base))
            nodes[nid] = _node(nid, p, p.parent, p.name, "agent", paths[p], None)
            aname = nodes[nid]["fm"].get("name", p.stem)
            nodes[nid].update(name="agent: " + aname, skill=aname)
            skills.setdefault(aname, nid)
    _root_context(tree, nodes)
    return base, nodes, skills
