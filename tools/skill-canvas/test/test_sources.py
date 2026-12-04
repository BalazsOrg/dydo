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
from unittest import mock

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


class PinnedCacheTests(unittest.TestCase):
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

    def test_two_builds_repairing_one_broken_cache_never_wipe_each_others_repair(self):
        """Build B inspects the broken cache before build A has repaired it, and would wipe it only
        after A installed its fresh copy: the interleaving that lost A's repair. Each event wait is
        a hang guard alone; none is waited out when the builds take turns."""
        git("init", "-q", "--bare", str(self.dest()))
        a_inspected, b_inspected, a_installed, b_wiped = (threading.Event() for _ in range(4))
        real_read, real_wipe, real_locked = sources.read_commit, sources._wipe, getattr(sources, "_locked", None)
        role = lambda: threading.current_thread().name  # noqa: E731

        def read_commit(repo, lib):
            try:
                return real_read(repo, lib)
            finally:
                if role() == "A" and not a_inspected.is_set():
                    a_inspected.set()
                    b_inspected.wait(60)
                elif role() == "B":
                    b_inspected.set()

        def wipe(path):
            if role() == "B":
                a_installed.wait(60)
            real_wipe(path)
            if role() == "B":
                b_wiped.set()

        @contextlib.contextmanager
        def locked(dest):
            if role() == "B":  # B waits its turn here: as far as A is concerned, it has had its go
                b_inspected.set()
                b_wiped.set()
            with real_locked(dest):
                yield

        def fetch(lib, dest):
            self.fetch(lib, dest)
            if role() == "A":
                a_installed.set()
                b_wiped.wait(60)

        trees, errors = {}, []

        def build():
            try:
                trees[role()] = sources.pinned(self.lib, self.cache, fetch=fetch)
            except BaseException as e:  # noqa: BLE001 - the test reports whatever a build raised
                errors.append(e)
        a, b = threading.Thread(target=build, name="A"), threading.Thread(target=build, name="B")
        with (mock.patch.object(sources, "read_commit", read_commit), mock.patch.object(sources, "_wipe", wipe),
              mock.patch.object(sources, "_locked", locked, create=True), contextlib.redirect_stderr(io.StringIO())):
            a.start()
            a_inspected.wait(60)
            b.start()
            a.join()
            b.join()
        self.assertEqual([], errors)
        self.assertEqual(1, self.fetches)
        for tree in trees.values():
            self.assert_pinned(tree)

    def test_a_fetch_that_never_yields_the_pinned_tree_stops_the_build(self):
        def empty(lib, dest):
            git("init", "-q", "--bare", str(dest))
        with self.assertRaises(SystemExit):
            sources.pinned(self.lib, self.cache, fetch=empty)


class WorkingTreeTests(unittest.TestCase):
    def test_a_symlink_the_canvas_would_read_is_recorded_by_its_target_never_followed(self):
        root = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, root)
        for rel, text in {**PINNED, **UNREAD}.items():
            (root / rel).parent.mkdir(parents=True, exist_ok=True)
            (root / rel).write_text(text)
        os.symlink("CLAUDE.md", root / "AGENTS.md")
        os.symlink("resources/r.md", root / "skills/a/alias.md")
        os.symlink(root / "skills/a/resources/r.md", root / "skills/a/absolute.md")
        os.symlink("/nowhere/r.md", root / "skills/a/away.md")
        tree = sources.working_tree(root, Library("fx", "fx", "fx", "0" * 40))
        self.assertEqual(PINNED, tree.files)
        # An absolute target inside the repository is recorded relative to the link; one outside, as written.
        self.assertEqual({"AGENTS.md": "CLAUDE.md", "skills/a/alias.md": "resources/r.md",
                          "skills/a/absolute.md": "resources/r.md", "skills/a/away.md": "/nowhere/r.md"}, tree.links)


CONTEXT = "Context, kept in docs.\n"


class RootContextLinks:
    """A repo-root context file is read whether it is a file or a symlink to a file in the repository,
    under its own name; a link that loops, dangles, leaves the repository or names a folder is skipped
    with a warning. Each reader runs these through its subclass's read()."""

    def roots(self, links, files=None):
        """The root context files and links read from a repository holding files plus links; and stderr."""
        tmp = Path(tempfile.mkdtemp())
        self.addCleanup(shutil.rmtree, tmp)
        src = tmp / "repo"
        base = {"skills/a/SKILL.md": "---\nname: a\n---\nAlpha.\n", "docs/context.md": CONTEXT, "deep/inner/x.md": "x\n"}
        for rel, text in {**base, **(files or {})}.items():
            (src / rel).parent.mkdir(parents=True, exist_ok=True)
            (src / rel).write_text(text)
        (tmp / "outside.md").write_text("Outside the repository.\n")
        for rel, target in links.items():
            os.symlink(target.format(outside=tmp / "outside.md", repo=src), src / rel)
        err = io.StringIO()
        with contextlib.redirect_stderr(err):
            tree = self.read(src)
        self.assertIn("skills/a/SKILL.md", tree.files)
        pick = lambda d: {k: v for k, v in d.items() if k in sources.ROOT_CONTEXT}  # noqa: E731
        return pick(tree.files), pick(tree.links), err.getvalue()

    def test_a_link_to_a_file_outside_the_read_folders_is_read_under_its_root_name(self):
        self.assertEqual(({"AGENTS.md": CONTEXT}, {}, ""), self.roots({"AGENTS.md": "docs/context.md"}))

    def test_a_link_is_followed_through_a_linked_folder_the_way_the_system_does(self):
        # Read as text, up/../../docs climbs out of the repository; on disk up is deep/inner.
        self.assertEqual(({"AGENTS.md": CONTEXT}, {}, ""), self.roots({"up": "deep/inner", "AGENTS.md": "up/../../docs/context.md"}))

    def test_a_link_to_the_other_root_context_file_is_that_file(self):
        self.assertEqual(({"CLAUDE.md": "Claude.\n"}, {"AGENTS.md": "CLAUDE.md"}, ""),
                         self.roots({"AGENTS.md": "CLAUDE.md"}, {"CLAUDE.md": "Claude.\n"}))

    def test_both_linked_to_one_file_are_that_file_once_under_agents_md(self):
        self.assertEqual(({"AGENTS.md": CONTEXT}, {"CLAUDE.md": "AGENTS.md"}, ""),
                         self.roots({"AGENTS.md": "docs/context.md", "CLAUDE.md": "./docs/context.md"}))

    def test_a_link_that_loops_dangles_leaves_the_repository_or_names_a_folder_is_skipped_with_a_warning(self):
        cases = {"loop": {"AGENTS.md": "AGENTS.md"}, "two-link loop": {"AGENTS.md": "CLAUDE.md", "CLAUDE.md": "AGENTS.md"},
                 "dangling": {"AGENTS.md": "docs/missing.md"}, "outside": {"AGENTS.md": "../outside.md"},
                 "absolute": {"AGENTS.md": "{outside}"}, "folder": {"AGENTS.md": "docs"},
                 "through a file": {"AGENTS.md": "docs/context.md/x.md"}}
        for why, links in cases.items():
            with self.subTest(why):
                files, kept, err = self.roots(links)
                self.assertEqual(({}, {}), (files, kept))
                for name in links:
                    self.assertIn(f"{name} is skipped", err)

    def test_a_broken_link_leaves_the_other_root_context_file_read(self):
        files, kept, err = self.roots({"AGENTS.md": "docs/missing.md"}, {"CLAUDE.md": "Claude.\n"})
        self.assertEqual(({"CLAUDE.md": "Claude.\n"}, {}), (files, kept))
        self.assertIn("AGENTS.md is skipped", err)


class WorkingTreeRootContextTests(RootContextLinks, unittest.TestCase):
    def read(self, src):
        return sources.working_tree(src, Library("fx", "fx", "fx", "0" * 40))

    def test_an_absolute_link_that_lands_in_the_repository_is_followed_there(self):
        cases = {"to a file": "{repo}/docs/context.md", "through ..": "{repo}/deep/../docs/context.md",
                 "through a linked folder": "{repo}/up/../../docs/context.md"}
        for why, target in cases.items():
            with self.subTest(why):
                self.assertEqual(({"AGENTS.md": CONTEXT}, {}, ""), self.roots({"up": "deep/inner", "AGENTS.md": target}))
        with self.subTest("to the other root context file"):
            self.assertEqual(({"CLAUDE.md": "Claude.\n"}, {"AGENTS.md": "CLAUDE.md"}, ""),
                             self.roots({"AGENTS.md": "{repo}/CLAUDE.md"}, {"CLAUDE.md": "Claude.\n"}))

    def test_an_absolute_link_that_leaves_the_repository_is_skipped_with_a_warning(self):
        files, kept, err = self.roots({"AGENTS.md": "{repo}/../outside.md"})
        self.assertEqual(({}, {}), (files, kept))
        self.assertIn("AGENTS.md is skipped", err)


class CommitRootContextTests(RootContextLinks, unittest.TestCase):
    def read(self, src):
        git("init", "-q", cwd=src)
        git("add", "-A", cwd=src)
        git("-c", "user.name=t", "-c", "user.email=t@t", "commit", "-qm", "pin", cwd=src)
        return sources.read_commit(src / ".git", Library("fx", "fx", "fx", git("rev-parse", "HEAD", cwd=src)))

    def test_an_absolute_link_is_skipped_even_into_the_repository_it_was_committed_from(self):
        # git stores the target verbatim: a pinned commit read anywhere else names no file of its own.
        files, kept, err = self.roots({"AGENTS.md": "{repo}/docs/context.md"})
        self.assertEqual(({}, {}), (files, kept))
        self.assertIn("AGENTS.md is skipped", err)


if __name__ == "__main__":
    unittest.main()
