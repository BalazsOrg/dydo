"""The held directory the assurance campaign publishes through (held_directory.py, POSIX side).

Spec: DYD-664's acceptance contract. Every write goes through a handle on the directory the run
created, never by its path once the handle is taken; leaves are created exclusively and never follow
a link; a directory replaced before or after the handle was taken gets no write, and the run fails
naming the path. Replacement is real: the path is renamed away and a link or a foreign directory put
in its place, at the two moments the contract names."""
import os
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

TOOLS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS))


@unittest.skipIf(sys.platform == 'win32', 'the POSIX side; Windows proof is hosted CI (DYD-664)')
class HeldDirectoryTests(unittest.TestCase):

    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.base = Path(folder.name).resolve()
        self.output = self.base / 'out' / 'published'
        self.foreign = self.base / 'foreign'
        self.foreign.mkdir()
        (self.foreign / 'identities.json').write_text('foreign', encoding='utf-8')

    def foreign_untouched(self):
        self.assertEqual(['identities.json'], sorted(os.listdir(self.foreign)))
        self.assertEqual('foreign', (self.foreign / 'identities.json').read_text(encoding='utf-8'))

    def replace(self, kind):
        """Move the directory at the output path away and put `kind` there instead."""
        os.rename(self.output, self.base / 'moved-away')
        if kind == 'link':
            os.symlink(self.foreign, self.output)
        elif kind == 'link to an empty directory':
            # The only target the link check alone stops: empty and this user's, like a fresh mkdir.
            (self.base / 'empty').mkdir()
            os.symlink(self.base / 'empty', self.output)
        else:
            os.rename(self.foreign, self.output)
            self.foreign = self.output

    def source_tree(self):
        """A tree two levels deep, so a copy recurses twice below its root."""
        source = self.base / 'source'
        (source / 'nested' / 'deeper').mkdir(parents=True)
        (source / 'top.txt').write_text('top', encoding='utf-8')
        (source / 'nested' / 'a.txt').write_text('a', encoding='utf-8')
        (source / 'nested' / 'deeper' / 'b.txt').write_text('b', encoding='utf-8')
        return source

    def assert_tree(self, folder):
        self.assertEqual('top', (folder / 'top.txt').read_text(encoding='utf-8'))
        self.assertEqual('a', (folder / 'nested' / 'a.txt').read_text(encoding='utf-8'))
        self.assertEqual('b', (folder / 'nested' / 'deeper' / 'b.txt').read_text(encoding='utf-8'))
        self.assertEqual(['a.txt', 'deeper'], sorted(os.listdir(folder / 'nested')))

    def test_a_held_directory_receives_its_files_and_trees(self):
        """Job: contract: DYD-664 acceptance 1, the run creates the output, and a file and a copied
        tree written through the handle land in it with their contents, every level of the tree"""
        import held_directory
        source = self.source_tree()
        with held_directory.create(self.output) as published:
            published.write_text('identities.json', '{}')
            published.copy_tree(source, 'raw')
        self.assertEqual('{}', (self.output / 'identities.json').read_text(encoding='utf-8'))
        self.assert_tree(self.output / 'raw')
        self.assertEqual(['identities.json', 'raw'], sorted(os.listdir(self.output)))

    def test_a_tree_copied_after_replacement_lands_in_the_held_directory(self):
        """Job: contract: DYD-664 acceptance 1, 3 and 5(b), a tree copied once the path was replaced by
        a link or a foreign directory lands, every level of it, in the held directory, and the run
        raises naming the path"""
        import held_directory
        for kind in ('link', 'directory'):
            with self.subTest(kind):
                self.setUp()
                source = self.source_tree()
                with self.assertRaises(OSError) as raised, held_directory.create(self.output) as published:
                    self.replace(kind)
                    published.copy_tree(source, 'raw')
                self.assertIn(str(self.output), str(raised.exception))
                self.foreign_untouched()
                self.assert_tree(self.base / 'moved-away' / 'raw')

    def test_an_existing_output_is_never_adopted(self):
        """Job: contract: DYD-664 acceptance 2, the run owns only a directory it created: an output that
        already exists, as a directory or a link to one, raises and gains no entry"""
        import held_directory
        for kind in ('directory', 'link'):
            with self.subTest(kind):
                self.output.parent.mkdir(exist_ok=True)
                if kind == 'directory':
                    os.rename(self.foreign, self.output)
                else:
                    os.symlink(self.foreign, self.output)
                with self.assertRaises(OSError), held_directory.create(self.output) as published:
                    published.write_text('written.json', 'written')
                target = self.output if kind == 'directory' else self.foreign
                self.assertEqual('foreign', (target / 'identities.json').read_text(encoding='utf-8'))
                self.assertEqual(['identities.json'], os.listdir(target))
                if kind == 'directory':
                    os.rename(self.output, self.foreign)
                else:
                    os.unlink(self.output)

    def test_a_directory_replaced_between_creation_and_holding_gets_no_write(self):
        """Job: contract: DYD-664 acceptance 2 and 5(a), an output replaced by a directory link or a
        foreign directory between its creation and the handle raises before any write"""
        import held_directory
        real_mkdir = os.mkdir
        for kind in ('link', 'link to an empty directory', 'directory'):
            with self.subTest(kind):
                self.setUp()

                def mkdir_then_replace(name, *args, **kwargs):
                    real_mkdir(name, *args, **kwargs)
                    if kwargs.get('dir_fd') is not None and name == self.output.name:
                        self.replace(kind)

                with mock.patch.object(held_directory.os, 'mkdir', side_effect=mkdir_then_replace):
                    with self.assertRaises(OSError), held_directory.create(self.output) as published:
                        published.write_text('written.json', 'written')
                self.foreign_untouched()
                if kind == 'link to an empty directory':
                    self.assertEqual([], os.listdir(self.base / 'empty'))

    def test_a_directory_replaced_while_held_keeps_its_writes_and_fails_naming_the_path(self):
        """Job: contract: DYD-664 acceptance 1, 3 and 5(b), once held, writes go to the held directory
        even when the path is replaced by a link or a foreign directory, and the run raises naming it"""
        import held_directory
        for kind in ('link', 'directory'):
            with self.subTest(kind):
                self.setUp()
                with self.assertRaises(OSError) as raised, held_directory.create(self.output) as published:
                    self.replace(kind)
                    published.write_text('written.json', 'written')
                self.assertIn(str(self.output), str(raised.exception))
                self.foreign_untouched()
                self.assertEqual('written', (self.base / 'moved-away' / 'written.json').read_text(encoding='utf-8'))

    def test_a_leaf_is_created_exclusively_and_never_through_a_link(self):
        """Job: contract: DYD-664 acceptance 1, a file name that already exists in the held directory,
        as a file or as a link to a foreign file, raises and leaves its target unchanged"""
        import held_directory
        for kind in ('file', 'link'):
            with self.subTest(kind):
                self.setUp()
                with self.assertRaises(OSError), held_directory.create(self.output) as published:
                    leaf = self.output / 'identities.json'
                    if kind == 'file':
                        leaf.write_text('first', encoding='utf-8')
                    else:
                        os.symlink(self.foreign / 'identities.json', leaf)
                    published.write_text('identities.json', 'second')
                self.foreign_untouched()
                if kind == 'file':
                    self.assertEqual('first', (self.output / 'identities.json').read_text(encoding='utf-8'))


if __name__ == '__main__':
    unittest.main()
