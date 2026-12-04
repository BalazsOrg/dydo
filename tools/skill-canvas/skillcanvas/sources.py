"""The skill libraries the canvas draws, and the files each one is read from.

dydo is read from this working tree. The external libraries are read from their pinned commits, out
of a bare repository in the cache: every object is checked against its hash on the way, so a cache
yields exactly the pinned tree or is wiped and fetched again. Fetched content is untrusted data:
git runs with hooks disabled and the file protocol refused, nothing is checked out, and nothing
fetched is ever executed.
"""
import contextlib
import fcntl
import hashlib
import os
import shutil
import subprocess
import sys
import tempfile
from dataclasses import dataclass, field
from pathlib import Path

ROOT_CONTEXT = ("AGENTS.md", "CLAUDE.md")


@dataclass(frozen=True)
class Library:
    key: str
    label: str
    repo: str
    sha: str
    sub: str = ""
    dirs: tuple = ("skills",)
    principle_rule: bool = False

    @property
    def url(self):
        return f"https://github.com/{self.repo}.git"

    @property
    def folders(self):
        prefix = f"{self.sub}/" if self.sub else ""
        return [f"{prefix}{d}/" for d in self.dirs]

    def wants(self, path):
        """Whether the canvas reads this repo-relative file as it is: markdown under the library's
        folders. Root context files are read by _root_context."""
        return path.endswith(".md") and any(path.startswith(f) for f in self.folders)

    def descends(self, folder):
        """Whether a repo-relative folder ("a/b/") can hold a file the canvas reads."""
        return any(f.startswith(folder) or folder.startswith(f) for f in self.folders)


@dataclass
class Tree:
    """A library's files by repo-relative path, and each path it would read that is a symlink, with the link's target."""
    files: dict = field(default_factory=dict)
    links: dict = field(default_factory=dict)


EXTERNAL = (
    Library("pstack", "pstack", "cursor/plugins", "4d765844c6c93c170ea776e338068c78f9d56030",
            sub="pstack", dirs=("skills", "agents"), principle_rule=True),
    Library("tstack", "tstack", "t3dotgg/tstack", "11e37a74d0a6868c121cd0910ab2b3bd9873b92a"),
    Library("matt", "Matt Pocock", "mattpocock/skills", "58af1d77d729302e277e034758973e42561a63f8"),
)

_SAFE_GIT = ("-c", "core.hooksPath=/dev/null", "-c", "core.symlinks=false",
             "-c", "protocol.file.allow=never", "-c", "advice.detachedHead=false")


class Unreadable(Exception):
    """The cache does not hold the pinned commit's tree intact."""


def _git(*args, cwd=None, stdin=None):
    env = {**os.environ, "GIT_TERMINAL_PROMPT": "0"}
    return subprocess.run(["git", *_SAFE_GIT, *args], cwd=cwd, env=env, check=True, input=stdin,
                          capture_output=True).stdout


def _objects(repo, shas, kind):
    """Each named object's content, read in one batch and checked against its hash."""
    out = _git("--git-dir", str(repo), "cat-file", "--batch", stdin="".join(s + "\n" for s in shas).encode())
    got, i = {}, 0
    for sha in shas:
        nl = out.index(b"\n", i)
        head = out[i:nl].split()
        if len(head) != 3 or head[1].decode() != kind:
            raise Unreadable(f"{sha}: {out[i:nl].decode(errors='replace')}")
        size = int(head[2])
        body = out[nl + 1:nl + 1 + size]
        if hashlib.sha1(f"{kind} {size}\0".encode() + body).hexdigest() != sha:
            raise Unreadable(f"{sha}: content does not match its hash")
        got[sha] = body
        i = nl + 2 + size
    return got


def _entries(raw):
    """A tree object's (mode, name, sha) entries."""
    i = 0
    while i < len(raw):
        sp, nul = raw.index(b" ", i), raw.index(b"\0", i)
        yield raw[i:sp].decode(), raw[sp + 1:nul].decode(), raw[nul + 1:nul + 21].hex()
        i = nul + 21


class Skipped(Exception):
    """A root context file names no file in the repository."""


def _follow(target, hops):
    """The path parts a symlink's target puts back on the walk, hops being the links followed so far."""
    if hops > 40:
        raise Skipped("it is a symlink loop")
    if target.startswith("/"):
        raise Skipped("its target is outside the repository")
    return target.split("/")


def _real_path(entry, path):
    """The repo-relative path of the file path names, each symlink on the way followed as the system
    follows it: relative to its folder, and ".." from wherever the links led. entry(p) tells what the
    repository holds at a resolved path p: ("link", target), ("file", _), ("dir", _) or None."""
    done, todo, kind, hops = [], path.split("/"), "dir", 0
    while todo:
        name = todo.pop(0)
        if kind != "dir":
            raise Skipped("its target is not a file in the repository")
        if name == "..":
            if not done:
                raise Skipped("its target is outside the repository")
            done.pop()
        elif name not in ("", "."):
            kind, value = entry("/".join([*done, name])) or (None, None)
            if kind is None:
                raise Skipped("its target does not exist")
            if kind == "link":
                hops += 1
                todo[:0], kind = _follow(value, hops), "dir"
            else:
                done.append(name)
    if kind != "file":
        raise Skipped("its target is not a file")
    return "/".join(done)


def _root_context(lib, entry, read, tree):
    """Adds each repo-root context file to tree under its own name, a symlink with the text of the file
    it finally names; a link naming no file in the repository is skipped with a warning. Root context
    files that are one file are drawn once: as the name that is that file, else as AGENTS.md, and the
    other becomes a link to it. read(p) is the text at a resolved path p."""
    real = {}
    for name in ROOT_CONTEXT:
        if entry(name) is None:
            continue
        try:
            real[name] = _real_path(entry, name)
        except Skipped as e:
            print(f"{lib.repo}: {name} is skipped: {e}", file=sys.stderr)
    for name, path in real.items():
        drawn = next(n for n in (path, *ROOT_CONTEXT) if real.get(n) == path)
        if drawn == name:
            tree.files[name] = read(path)
        else:
            tree.links[name] = drawn


def _commit_entry(repo, root):
    """What the tree root holds at a resolved repo-relative path, as _real_path asks."""
    listings, kinds = {}, {"120000": "link", "100644": "file", "100755": "file", "40000": "dir"}

    def entry(path):
        mode, sha = "40000", root
        for name in path.split("/"):
            if mode != "40000":
                return None
            if sha not in listings:
                listings[sha] = {n: (m, s) for m, n, s in _entries(_objects(repo, [sha], "tree")[sha])}
            mode, sha = listings[sha].get(name, (None, None))
        if mode == "120000":
            return "link", _objects(repo, [sha], "blob")[sha].decode(errors="replace")
        return (kinds[mode], sha) if mode in kinds else None
    return entry


def read_commit(repo, lib):
    """The files the canvas reads from lib's pinned commit, walked a tree level at a time."""
    commit = _objects(repo, [lib.sha], "commit")[lib.sha]
    if not commit.startswith(b"tree "):
        raise Unreadable(f"{lib.sha}: commit names no tree")
    root = commit[5:45].decode()
    level, blobs, links = {"": root}, {}, {}
    while level:
        trees, deeper = _objects(repo, sorted(set(level.values())), "tree"), {}
        for prefix, tsha in level.items():
            for mode, name, sha in _entries(trees[tsha]):
                path = prefix + name
                if mode == "40000" and lib.descends(path + "/"):
                    deeper[path + "/"] = sha
                elif mode in ("100644", "100755") and lib.wants(path):
                    blobs[path] = sha
                elif mode == "120000" and lib.wants(path):
                    links[path] = sha
        level = deeper
    content = {sha: body.decode("utf-8", errors="replace") for sha, body in
               _objects(repo, sorted(set(blobs.values()) | set(links.values())), "blob").items()}
    tree = Tree({p: content[s] for p, s in blobs.items()}, {p: content[s] for p, s in links.items()})
    entry = _commit_entry(repo, root)

    def read(path):
        sha = entry(path)[1]
        return _objects(repo, [sha], "blob")[sha].decode("utf-8", errors="replace")
    _root_context(lib, entry, read, tree)
    return tree


def _wipe(path):
    if path.is_dir() and not path.is_symlink():
        shutil.rmtree(path)
    else:
        path.unlink(missing_ok=True)


def _transfer(lib, repo):
    """Fetch lib's pinned commit alone from its remote into a new bare repository at repo."""
    _git("init", "-q", "--bare", str(repo))
    _git("--git-dir", str(repo), "fetch", "-q", "--depth", "1", "--no-tags", lib.url, lib.sha)


def fetch(lib, dest, transfer=_transfer):
    """Fetch lib's pinned commit alone into a new bare repository at dest. Each fetch fills a
    temporary repository of its own and renames it into place in one step, so builds sharing a cold
    cache never touch each other's work; when another build placed dest first, its copy is kept."""
    dest.parent.mkdir(parents=True, exist_ok=True)
    partial = Path(tempfile.mkdtemp(prefix=f".{dest.name}.", suffix=".partial", dir=dest.parent))
    try:
        transfer(lib, partial)
        try:
            partial.rename(dest)
        except OSError:
            if not dest.is_dir():
                raise
    finally:
        _wipe(partial)


def _why(e):
    return e.stderr.decode(errors="replace").strip() if isinstance(e, subprocess.CalledProcessError) else str(e)


@contextlib.contextmanager
def _locked(dest):
    """An exclusive lock on dest's cache entry for the life of the block, held on a lock file beside it
    that is never removed, so builds sharing a cache inspect, wipe and install that entry in turn."""
    dest.parent.mkdir(parents=True, exist_ok=True)
    with open(dest.parent / f".{dest.name}.lock", "a") as f:
        fcntl.flock(f, fcntl.LOCK_EX)
        yield


def pinned(lib, cache, fetch=fetch):
    """lib's files at its pinned commit. A cache that does not yield that tree is wiped and fetched
    again, one build at a time; a copy another build placed first is verified, never wiped."""
    dest = Path(cache) / f"{lib.key}-{lib.sha}.git"
    broken = (Unreadable, subprocess.CalledProcessError, ValueError)
    with _locked(dest):
        if dest.exists() or dest.is_symlink():
            try:
                return read_commit(dest, lib)
            except broken as e:
                print(f"{lib.repo}: cache {dest.name} is not the pinned tree ({_why(e)}); fetching again", file=sys.stderr)
            _wipe(dest)
        fetch(lib, dest)
        try:
            return read_commit(dest, lib)
        except broken as e:
            raise SystemExit(f"{lib.repo}: fetched {lib.sha} but cannot read its tree: {_why(e)}") from e


def _link_target(root, link):
    """A working-tree symlink's target, written relative to the link's folder. An absolute target is
    resolved as the system resolves it; one that lands inside root is rewritten relative, and one that
    lands outside stays absolute, which no reader follows."""
    target = os.readlink(link)
    if not os.path.isabs(target):
        return target
    real, base = os.path.realpath(target), os.path.realpath(root)
    if os.path.commonpath([real, base]) != base:
        return target
    return Path(os.path.relpath(real, os.path.realpath(link.parent))).as_posix()


def working_tree(root, lib):
    """lib's files as they are in the working tree at root. A symlink under the library's folders is
    recorded by its target, never followed; root context files are read as _root_context says."""
    tree = Tree()
    found = [Path(dirpath) / name for folder in lib.folders for dirpath, _, names in os.walk(root / folder) for name in names]
    for p in found:
        rel = p.relative_to(root).as_posix()
        if p.is_symlink() and lib.wants(rel):
            tree.links[rel] = _link_target(root, p)
        elif p.is_file() and lib.wants(rel):
            tree.files[rel] = p.read_text(encoding="utf-8", errors="replace")

    def entry(path):
        p = root / path
        if p.is_symlink():
            return "link", _link_target(root, p)
        if p.is_file():
            return "file", None
        return ("dir", None) if p.is_dir() else None
    _root_context(lib, entry, lambda path: (root / path).read_text(encoding="utf-8", errors="replace"), tree)
    return tree


def dydo(repo_root):
    """dydo's own library: the working tree's skills/, labelled with HEAD and whether the tree is dirty."""
    short = _git("rev-parse", "--short", "HEAD", cwd=repo_root).decode().strip()
    dirty = _git("status", "--porcelain", cwd=repo_root).strip() != b""
    return Library("dydo", "dydo", "dydo (working tree)", short + ("+dirty" if dirty else ""))


def repo_root(start):
    return Path(_git("rev-parse", "--show-toplevel", cwd=start).decode().strip())
