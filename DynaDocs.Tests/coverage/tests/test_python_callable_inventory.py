"""Deferred class annotations contribute to the coverage of their physical owner."""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import python_runtime as runtime


_PATH = 'library.py'
_SOURCE = '''class Library:
    key: str = "docs"
    def authored(self):
        return self.key
    @property
    def label(self):
        return lambda: lambda: self.key

def build(enabled):
    class Local:
        if enabled:
            key: str
    return Local
'''


class CallableInventoryTests(unittest.TestCase):
    def test_deferred_fields_are_measured_under_the_module_and_enclosing_function(self):
        """Job: trap: DYD-2359 and DYD-3065, deferred class fields broke callable coverage."""
        sources = {_PATH: _SOURCE}
        fresh = self._measure(sources, None)
        cache = runtime.inventory_cache(sources)
        self.assertIsNotNone(cache)
        self.assertEqual(self._measure(sources, cache), fresh)

    def _measure(self, sources, cache):
        namespace = {}
        with runtime.CallableWitness(sources, cache) as witness:
            exec(compile(_SOURCE, _PATH, 'exec'), namespace)
            library = namespace['Library']
            instance = library()
            self.assertEqual(instance.authored(), 'docs')
            self.assertEqual(instance.label()(), 'docs')
            enabled = namespace['build'](True)
            disabled = namespace['build'](False)
            self.assertEqual(disabled.__annotations__, {})
            module_hits = witness.module_rows()[0]['body_lines']['2']
            rows = {row['id']: row for row in witness.rows()}
            function_hits = rows['build:9:0']['body_lines']['12']
            self.assertEqual(library.__annotations__, {'key': str})
            self.assertEqual(enabled.__annotations__, {'key': str})

        module, = witness.module_rows()
        rows = witness.rows()
        self.assertGreater(module['body_lines']['2'], module_hits)
        self.assertEqual(module['execution_count'], 1)
        self.assertCountEqual([(row['id'], row['execution_count']) for row in rows], [
            ('Library.authored:3:4', 1),
            ('Library.label:6:4', 1),
            ('Library.label.<locals>.<lambda>:7:15', 1),
            ('Library.label.<locals>.<lambda>.<locals>.<lambda>:7:23', 1),
            ('build:9:0', 2),
        ])
        build = next(row for row in rows if row['id'] == 'build:9:0')
        self.assertGreater(build['body_lines']['12'], function_hits)
        return module, rows

    def test_authored_annotate_keeps_its_own_identity(self):
        """Job: trap: DYD-2359, filtering on the helper name alone drops an authored method."""
        source = 'class Manual:\n    def __annotate__(self):\n        return 42\n'
        rows = runtime.callable_inventory(source, _PATH)
        self.assertEqual([row['id'] for row in rows], ['Manual.__annotate__:2:4'])


if __name__ == '__main__':
    unittest.main()
