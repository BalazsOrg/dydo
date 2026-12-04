"""Reference detection: which file of a library points at which.

Four rules draw an arrow: a markdown link or bare path to another file (`link`), a `/skill` or
backtick mention of a real skill (`mention`), a bold skill name that matches a real skill in the
same library (`bold`), and pstack's principle naming rule (`convention`): in poteto-mode, "Each
leaf is the **principle-<title>** skill, with the title in kebab case", and its Playbooks list
names files under playbooks/ the same way.
"""
import posixpath
import re
from pathlib import PurePosixPath

from .sources import ROOT_CONTEXT

ROOT = PurePosixPath("/")
PATH_RE = re.compile(r"\]\(([^)\s#]+\.md)(?:#[^)]*)?\)|(?<![\w/.])((?:\.\.?/)?(?:[\w.<>-]+/)*[\w<>-]+\.md)\b")
MENTION_RE = re.compile(r"`/?([a-z0-9][a-z0-9-]*)`|(?<![\w/.:<])/([a-z][a-z0-9-]+)\b(?![/.\w])")
BOLD_RE = re.compile(r"\*\*([^*\n]+?)\*\*(\s+principle)?")
PRINCIPLE_RE = re.compile(r"\bprinciple-[a-z0-9-]+[a-z0-9]")
PRINCIPLE_ENTRY_RE = re.compile(r"^- \*\*(.+?)\.?\*\*(?: \(\*\*(principle-[a-z0-9-]+)\*\*\))?", re.M)
PLAYBOOK_RE = re.compile(r"\*\*([^*\n]+?)\*\* playbook")
FRONTMATTER_RE = re.compile(r"^---\n.*?\n---\n", re.S)


def kebab(title):
    t = re.sub(r"[^a-z0-9\s-]", "", title.lower().strip())
    return re.sub(r"\s+", "-", t).strip("-")


class Graph:
    """Edges of one library, keyed (source, target), each with its rule kinds and some evidence."""

    def __init__(self):
        self.edges = {}

    def add(self, a, b, kind, evidence):
        if b is None or a == b:
            return
        e = self.edges.setdefault((a, b), dict(source=a, target=b, kinds=set(), evidence=[]))
        e["kinds"].add(kind)
        if len(e["evidence"]) < 3:
            e["evidence"].append(evidence)


class Resolver:
    def __init__(self, base, nodes, skills):
        self.base, self.nodes, self.skills = base, nodes, skills
        self.by_path = {posixpath.normpath(p): nid for nid, n in nodes.items() for p in [n["path"], *n["aliases"]]}

    def path(self, n, ref, bare=False):
        """The node a written path points at, trying the readings a skill author might mean. A root
        context file named bare, outside a link, means the one at the repository root; written as a
        path, it is read by that path first, and at the root only when nothing nearer holds it."""
        fdir, sdir = PurePosixPath(n["path"]).parent, PurePosixPath(n["skilldir"])
        near = [fdir / ref, sdir / ref, self.base / ref]
        root = [ROOT / ref] if posixpath.normpath(ref) in ROOT_CONTEXT else []
        for c in (root + near if bare and ref in ROOT_CONTEXT else near + root):
            hit = self.by_path.get(posixpath.normpath(c))
            if hit:
                return hit
        return (self._same_skill(n, ref) or self._skill_md(ref) or self._under_skill(ref)
                or self._unique_suffix(ref))

    def _same_skill(self, n, ref):
        bn = posixpath.basename(ref)
        same = [i for i, x in self.nodes.items() if x["skilldir"] == n["skilldir"] and x["rel"].endswith(bn)
                and (x["rel"] == ref or x["rel"].endswith("/" + ref) or x["rel"] == bn)]
        return same[0] if len(same) == 1 else None

    def _skill_md(self, ref):
        parts = PurePosixPath(ref).parts
        if len(parts) >= 2 and parts[-1] == "SKILL.md" and parts[-2] in self.skills:
            return self.skills[parts[-2]]
        return None

    def _under_skill(self, ref):
        parts = PurePosixPath(ref).parts
        for i, p in enumerate(parts[:-1]):
            if p in self.skills:
                c = PurePosixPath(self.nodes[self.skills[p]]["skilldir"]) / PurePosixPath(*parts[i + 1:])
                hit = self.by_path.get(posixpath.normpath(c))
                if hit:
                    return hit
        return None

    def _unique_suffix(self, ref):
        if "/" not in ref or ref.startswith("../../"):
            return None
        suf = "/" + ref.lstrip("./")
        hits = [i for i, x in self.nodes.items() if x["path"].endswith(suf)]
        return hits[0] if len(hits) == 1 else None


def _links(g, r, nid, n, body, unresolved):
    for m in PATH_RE.finditer(body):
        ref = m.group(1) or m.group(2)
        if ref.startswith("http") or "<name>" in ref or "<title>" in ref:
            continue
        target = r.path(n, ref, bare=m.group(2) is not None)
        if target:
            g.add(nid, target, "link", m.group(0)[:80])
        else:
            unresolved.append((nid, ref))


def _names(g, skills, nid, body):
    for m in MENTION_RE.finditer(body):
        nm = m.group(1) or m.group(2)
        if nm in skills:
            g.add(nid, skills[nm], "mention", m.group(0))
    for m in BOLD_RE.finditer(body):
        nm = m.group(1).strip().rstrip(".")
        if nm in skills:
            g.add(nid, skills[nm], "bold", m.group(0))
        elif m.group(2) and ("principle-" + nm) in skills:
            g.add(nid, skills["principle-" + nm], "bold", m.group(0))
    for m in PRINCIPLE_RE.finditer(body):
        if m.group(0) in skills:
            g.add(nid, skills[m.group(0)], "mention", m.group(0))


def _section(body, heading, nid, unresolved):
    m = re.search(rf"## {heading}\n(.*?)(?=\n## |\Z)", body, re.S)
    if not m:
        unresolved.append((nid, f"no '## {heading}' section for the principle rule"))
    return m.group(1) if m else ""


def _principle_index(g, r, nid, body, unresolved):
    """poteto-mode's index: each Principles entry and each Playbooks title names its leaf."""
    sdir = PurePosixPath(r.nodes[nid]["skilldir"])
    for m in PRINCIPLE_ENTRY_RE.finditer(_section(body, "Principles", nid, unresolved)):
        title, named = m.group(1).rstrip("."), m.group(2)
        target = named or "principle-" + kebab(title)
        if target in r.skills:
            g.add(nid, r.skills[target], "convention", m.group(0))
        else:
            unresolved.append((nid, f"principle entry '{title}' -> {target}"))
    lines = [ln for ln in _section(body, "Playbooks", nid, unresolved).strip().split("\n") if ln.strip()]
    for title in [t.strip().rstrip(".") for t in (lines[-1].split(",") if lines else [])]:
        rel = "playbooks/" + kebab(title) + ".md"
        tgt = r.by_path.get(posixpath.normpath(sdir / rel))
        if tgt:
            g.add(nid, tgt, "convention", f"Playbooks list: {title}")
        else:
            unresolved.append((nid, f"playbook '{title}' -> {rel}"))


def _playbook_mentions(g, r, nid, body):
    pm = r.skills.get("poteto-mode")
    if not pm:
        return
    pmdir = PurePosixPath(r.nodes[pm]["skilldir"])
    for m in PLAYBOOK_RE.finditer(body):
        g.add(nid, r.by_path.get(posixpath.normpath(pmdir / "playbooks" / (kebab(m.group(1)) + ".md"))),
              "convention", m.group(0))


def resolve(lib, base, nodes, skills):
    """Return (edges, unresolved references, principle skills poteto-mode's index misses)."""
    g, r, unresolved = Graph(), Resolver(base, nodes, skills), []
    for nid, n in nodes.items():
        body = FRONTMATTER_RE.sub("", n["text"], count=1)
        _links(g, r, nid, n, body, unresolved)
        _names(g, skills, nid, body)
        if not lib.principle_rule:
            continue
        if n["kind"] == "skill" and n["name"] == "poteto-mode":
            _principle_index(g, r, nid, body, unresolved)
        _playbook_mentions(g, r, nid, body)
    missing = []
    if lib.principle_rule and "poteto-mode" in skills:
        reached = {t for (s, t) in g.edges if s == skills["poteto-mode"]}
        missing = sorted({nm for nm, sid in skills.items() if nm.startswith("principle-") and sid not in reached})
    return list(g.edges.values()), unresolved, missing
