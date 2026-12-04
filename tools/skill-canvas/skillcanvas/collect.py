"""Collect a library's files: one node per SKILL.md, per markdown resource beside it, and per agent."""
import re
from pathlib import Path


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


def _read(path):
    return path.read_text(encoding="utf-8", errors="replace")


def _inside(path, base):
    return not path.is_symlink() and path.resolve().is_relative_to(base.resolve())


def _node(nid, path, skilldir, rel, kind, text, fm, name):
    return dict(id=nid, path=str(path), skilldir=str(skilldir), rel=str(rel), kind=kind,
                text=text, fm=fm, name=name, skill=name)


def collect(lib, root):
    """Return (base, nodes by id, skill name -> node id) for lib checked out at root."""
    base = Path(root) / lib.sub
    skill_dirs = sorted({p.parent for d in lib.dirs for p in (base / d).rglob("SKILL.md")
                         if ".git" not in p.parts and _inside(p, base)})
    files = {}
    for sd in skill_dirs:
        for p in sd.rglob("*.md"):
            owner = max((d for d in skill_dirs if p.is_relative_to(d)), key=lambda d: len(d.parts))
            if "scripts" not in p.relative_to(sd).parts and owner == sd and _inside(p, base):
                files[str(p)] = sd
    nodes, skills = {}, {}
    for path, sd in sorted(files.items()):
        p = Path(path)
        rel = p.relative_to(sd)
        text = _read(p)
        fm = frontmatter(text)
        nid = str(p.relative_to(base))
        if str(rel) == "SKILL.md":
            name = fm.get("name") or sd.name
            nodes[nid] = _node(nid, p, sd, rel, "skill", text, fm, name)
            skills[name] = nid
            skills.setdefault(sd.name, nid)
        else:
            nodes[nid] = _node(nid, p, sd, rel, "resource", text, fm, None)
    for n in nodes.values():
        if n["kind"] == "resource":
            owner = skills.get(Path(n["skilldir"]).name)
            sname = nodes[owner]["name"] if owner else Path(n["skilldir"]).name
            n["name"] = f"{sname} / {n['rel']}"
            n["skill"] = sname
    if "agents" in lib.dirs:
        for p in sorted((base / "agents").glob("*.md")):
            if not _inside(p, base):
                continue
            text = _read(p)
            fm = frontmatter(text)
            aname = fm.get("name", p.stem)
            nid = str(p.relative_to(base))
            nodes[nid] = _node(nid, p, p.parent, p.name, "agent", text, fm, "agent: " + aname)
            nodes[nid]["skill"] = aname
            skills.setdefault(aname, nid)
    return base, nodes, skills
