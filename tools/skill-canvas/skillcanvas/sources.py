"""The skill libraries the canvas draws, and fetching the external ones at their pinned commits.

Fetched trees are untrusted data: git runs with hooks disabled and symlinks checked out as plain
files, and nothing inside them is ever executed.
"""
import os
import shutil
import subprocess
from dataclasses import dataclass
from pathlib import Path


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


EXTERNAL = (
    Library("pstack", "pstack", "cursor/plugins", "4d765844c6c93c170ea776e338068c78f9d56030",
            sub="pstack", dirs=("skills", "agents"), principle_rule=True),
    Library("tstack", "tstack", "t3dotgg/tstack", "11e37a74d0a6868c121cd0910ab2b3bd9873b92a"),
    Library("matt", "Matt Pocock", "mattpocock/skills", "58af1d77d729302e277e034758973e42561a63f8"),
)

_SAFE_GIT = ("-c", "core.hooksPath=/dev/null", "-c", "core.symlinks=false",
             "-c", "protocol.file.allow=never", "-c", "advice.detachedHead=false")


def _git(*args, cwd=None):
    env = {**os.environ, "GIT_TERMINAL_PROMPT": "0"}
    return subprocess.run(["git", *_SAFE_GIT, *args], cwd=cwd, env=env, check=True,
                          capture_output=True, text=True).stdout.strip()


def _head(path):
    return _git("rev-parse", "HEAD", cwd=path)


def fetch(lib, cache):
    """Return the root of lib checked out at its pinned SHA, fetching it into cache when absent."""
    dest = cache / f"{lib.key}-{lib.sha}"
    if (dest / ".git").is_dir() and _head(dest) == lib.sha:
        return dest
    partial = cache / f".{lib.key}-{lib.sha}.partial"
    shutil.rmtree(partial, ignore_errors=True)
    shutil.rmtree(dest, ignore_errors=True)
    partial.mkdir(parents=True)
    _git("init", "-q", cwd=partial)
    _git("fetch", "-q", "--depth", "1", "--no-tags", lib.url, lib.sha, cwd=partial)
    _git("checkout", "-q", "FETCH_HEAD", cwd=partial)
    got = _head(partial)
    if got != lib.sha:
        raise SystemExit(f"{lib.repo}: fetched {got}, pinned {lib.sha}")
    partial.rename(dest)
    return dest


def dydo(repo_root):
    """dydo's own library: the working tree's skills/, labelled with HEAD and whether the tree is dirty."""
    short = _git("rev-parse", "--short", "HEAD", cwd=repo_root)
    dirty = _git("status", "--porcelain", cwd=repo_root) != ""
    return Library("dydo", "dydo", "dydo (working tree)", short + ("+dirty" if dirty else ""))


def repo_root(start):
    return Path(_git("rev-parse", "--show-toplevel", cwd=start))
