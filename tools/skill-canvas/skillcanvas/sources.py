"""The skill libraries the canvas draws, and the files each one is read from.

dydo is read from this working tree. The external libraries are read from their pinned commits, out
of a bare repository in the cache: every object is checked against its hash on the way, so a cache
yields exactly the pinned tree or is wiped and fetched again. Fetched content is untrusted data:
git runs with hooks disabled and the file protocol refused, nothing is checked out, and nothing
fetched is ever executed.
"""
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
        """Whether the canvas reads this repo-relative file: markdown under the library's folders,
        or a root context file at the repository root."""
        return path in ROOT_CONTEXT or (path.endswith(".md") and any(path.startswith(f) for f in self.folders))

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


def read_commit(repo, lib):
    """The files the canvas reads from lib's pinned commit, walked a tree level at a time."""
    commit = _objects(repo, [lib.sha], "commit")[lib.sha]
    if not commit.startswith(b"tree "):
        raise Unreadable(f"{lib.sha}: commit names no tree")
    level, blobs, links = {"": commit[5:45].decode()}, {}, {}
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
    return Tree({p: content[s] for p, s in blobs.items()}, {p: content[s] for p, s in links.items()})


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


def pinned(lib, cache, fetch=fetch):
    """lib's files at its pinned commit. A cache that does not yield that tree is wiped and fetched again."""
    dest = Path(cache) / f"{lib.key}-{lib.sha}.git"
    broken = (Unreadable, subprocess.CalledProcessError, ValueError)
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


def working_tree(root, lib):
    """lib's files as they are in the working tree at root; a symlink is recorded by its target, never followed."""
    tree = Tree()
    found = [Path(dirpath) / name for folder in lib.folders for dirpath, _, names in os.walk(root / folder) for name in names]
    for p in found + [root / name for name in ROOT_CONTEXT]:
        rel = p.relative_to(root).as_posix()
        if p.is_symlink() and lib.wants(rel):
            tree.links[rel] = os.readlink(p)
        elif p.is_file() and lib.wants(rel):
            tree.files[rel] = p.read_text(encoding="utf-8", errors="replace")
    return tree


def dydo(repo_root):
    """dydo's own library: the working tree's skills/, labelled with HEAD and whether the tree is dirty."""
    short = _git("rev-parse", "--short", "HEAD", cwd=repo_root).decode().strip()
    dirty = _git("status", "--porcelain", cwd=repo_root).strip() != b""
    return Library("dydo", "dydo", "dydo (working tree)", short + ("+dirty" if dirty else ""))


def repo_root(start):
    return Path(_git("rev-parse", "--show-toplevel", cwd=start).decode().strip())
