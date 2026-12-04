"""A pinned library is read from its commit: a warm cache yields exactly that tree, and a cache that
does not is wiped and fetched again, never trusted and never crashed on."""
import contextlib
import io
import os
import shutil
import subprocess
import sys
import tempfile
import threading
import unittest
import zlib
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from skillcanvas import sources  # noqa: E402
from skillcanvas.sources import Library  # noqa: E402

PINNED = {
    "skills/a/SKILL.md": "---\nname: a\n---\nAlpha.\n",
    "skills/a/resources/r.md": "Resource.\n",
    "CLAUDE.md": "Root context.\n",
}
UNREAD = {"README.md": "Not read.\n", "skills/a/run.sh": "echo never\n", "docs/x.md": "Outside skills.\n"}


def git(*args, cwd=None):
    return subprocess.run(["git", "-c", "protocol.file.allow=always", "-c", "fetch.unpackLimit=1000", *args],
                          cwd=cwd, check=True, capture_output=True, text=True).stdout.strip()


class PinnedCache(unittest.TestCase):
    def setUp(self):
        self.tmp = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, self.tmp)
        self.src = self.tmp / "src"
        for rel, text in {**PINNED, **UNREAD}.items():
            (self.src / rel).parent.mkdir(parents=True, exist_ok=True)
            (self.src / rel).write_text(text)
        os.symlink("CLAUDE.md", self.src / "AGENTS.md")
        os.symlink("../../README.md", self.src / "skills/a/link.md")
        git("init", "-q", cwd=self.src)
        git("add", "-A", cwd=self.src)
        git("-c", "user.name=t", "-c", "user.email=t@t", "commit", "-qm", "pin", cwd=self.src)
        self.lib = Library("fx", "fx", "fx", git("rev-parse", "HEAD", cwd=self.src))
        self.cache = self.tmp / "cache"
        self.fetches = 0

    def fetch(self, lib, dest):
        """Stands in for the network fetch: the pinned commit alone, in a bare repository, objects loose."""
        self.fetches += 1
        git("init", "-q", "--bare", str(dest))
        git("--git-dir", str(dest), "fetch", "-q", str(self.src), lib.sha)

    def read(self):
        with contextlib.redirect_stderr(io.StringIO()):
            return sources.pinned(self.lib, self.cache, fetch=self.fetch)

    def dest(self):
        return self.cache / f"fx-{self.lib.sha}.git"

    def assert_pinned(self, tree):
        self.assertEqual(PINNED, tree.files)
        self.assertEqual({"AGENTS.md": "CLAUDE.md", "skills/a/link.md": "../../README.md"}, tree.links)

    def test_a_cold_cache_fetches_once_and_yields_only_the_pinned_files_the_canvas_reads(self):
        self.assert_pinned(self.read())
        self.assertEqual(1, self.fetches)

    def test_a_warm_cache_is_read_without_fetching(self):
        self.read()
        self.assert_pinned(self.read())
        self.assertEqual(1, self.fetches)

    def test_files_written_into_the_cache_change_nothing(self):
        self.read()
        for rel in ("skills/a/SKILL.md", "skills/b/SKILL.md", "CLAUDE.md"):
            (self.dest() / rel).parent.mkdir(parents=True, exist_ok=True)
            (self.dest() / rel).write_text("tampered\n")
        self.assert_pinned(self.read())
        self.assertEqual(1, self.fetches)

    def test_an_object_whose_content_does_not_match_its_hash_is_wiped_and_fetched_again(self):
        self.read()
        sha = git("rev-parse", "HEAD:skills/a/SKILL.md", cwd=self.src)
        obj = self.dest() / "objects" / sha[:2] / sha[2:]
        obj.chmod(0o644)
        obj.write_bytes(zlib.compress(b"blob 9\0tampered\n"))
        self.assert_pinned(self.read())
        self.assertEqual(2, self.fetches)

    def test_a_cache_that_is_not_a_repository_is_wiped_and_fetched_again(self):
        self.read()
        (self.dest() / "HEAD").unlink()
        self.assert_pinned(self.read())
        self.assertEqual(2, self.fetches)

    def test_a_partial_cache_missing_objects_is_wiped_and_fetched_again(self):
        self.read()
        shutil.rmtree(self.dest() / "objects" / git("rev-parse", "HEAD^{tree}", cwd=self.src)[:2])
        self.assert_pinned(self.read())
        self.assertEqual(2, self.fetches)

    def test_a_cache_without_the_pinned_commit_is_wiped_and_fetched_again(self):
        git("init", "-q", "--bare", str(self.dest()))
        self.assert_pinned(self.read())
        self.assertEqual(1, self.fetches)

    def test_two_cold_fetches_into_one_cache_at_once_both_end_on_the_pinned_tree(self):
        """Both fetches start their repository before either transfers a byte, the interleaving two
        builds sharing one empty cache can hit; neither may wipe or claim the other's work."""
        both_started = threading.Barrier(2, timeout=60)

        def transfer(lib, repo):
            git("init", "-q", "--bare", str(repo))
            both_started.wait()
            git("--git-dir", str(repo), "fetch", "-q", str(self.src), lib.sha)

        errors = []

        def build():
            try:
                sources.fetch(self.lib, self.dest(), transfer=transfer)
            except Exception as e:  # noqa: BLE001 - the test reports whatever a fetch raised
                errors.append(e)
                both_started.abort()

        threads = [threading.Thread(target=build) for _ in range(2)]
        for t in threads:
            t.start()
        for t in threads:
            t.join()
        self.assertEqual([], errors)
        self.assert_pinned(sources.read_commit(self.dest(), self.lib))
        self.assertEqual([self.dest().name], [p.name for p in self.cache.iterdir()])

    def test_a_fetch_that_never_yields_the_pinned_tree_stops_the_build(self):
        def empty(lib, dest):
            git("init", "-q", "--bare", str(dest))
        with self.assertRaises(SystemExit):
            sources.pinned(self.lib, self.cache, fetch=empty)


class WorkingTree(unittest.TestCase):
    def test_a_symlink_the_canvas_would_read_is_recorded_by_its_target_never_followed(self):
        root = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, root)
        for rel, text in {**PINNED, **UNREAD}.items():
            (root / rel).parent.mkdir(parents=True, exist_ok=True)
            (root / rel).write_text(text)
        os.symlink("CLAUDE.md", root / "AGENTS.md")
        os.symlink("resources/r.md", root / "skills/a/alias.md")
        tree = sources.working_tree(root, Library("fx", "fx", "fx", "0" * 40))
        self.assertEqual(PINNED, tree.files)
        self.assertEqual({"AGENTS.md": "CLAUDE.md", "skills/a/alias.md": "resources/r.md"}, tree.links)


if __name__ == "__main__":
    unittest.main()
