"""DYD-2359: field annotations and class decorators must preserve authored callables."""
import sys
import types
import unittest
from itertools import product
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import python_runtime as runtime


_PATH = 'library.py'


def _declaration(annotated, decorated):
    decorator = '@dataclass(frozen=True)' if decorated else ''
    annotation = ': str' if annotated else ''
    return 'from dataclasses import dataclass\n' + '\n' * 21 + f'''{decorator}
class Library:
    key{annotation} = ""
    def authored(self):
        return self.key
    @property
    def label(self):
        return lambda: lambda: self.key
'''


def _constant_paths(parent, failed, trail=()):
    """Recompilation can suggest multiple enclosing paths for the same signature."""
    for index, code in enumerate(parent.co_consts):
        if isinstance(code, types.CodeType):
            path = trail + ((parent.co_qualname, index),)
            if (code.co_name == failed.co_name and code.co_flags == failed.co_flags
                    and runtime._key(code) == runtime._key(failed)):
                yield path
            yield from _constant_paths(code, failed, path)


def _span(node):
    return node.lineno, node.col_offset, node.end_lineno, node.end_col_offset


def _explain_join(error):
    """Record the failed join's evidence without changing the inventory or its verdict."""
    trace = error.__traceback__
    while trace and trace.tb_frame.f_code is not runtime._callable_inventory.__code__:
        trace = trace.tb_next
    if not trace or not str(error).startswith('Missing or ambiguous callable body/code-object join:'):
        return

    state = trace.tb_frame.f_locals
    code, points = state['code'], state['points']
    root = compile(state['tree'], code.co_filename, 'exec', dont_inherit=True)
    error.add_note(f'{code.co_name=} {code.co_qualname=} {code.co_firstlineno=} {code.co_flags=}')
    error.add_note(f'Possible enclosing constants: {list(_constant_paths(root, code))}')
    error.add_note(f'Raw positions: {tuple(code.co_positions())}\nJoin positions: {points}')
    for node in state['nodes']:
        body = runtime._body(node)
        name = getattr(node, 'name', '<lambda>')
        contains = bool(points) and all(runtime._body_contains(body, point) for point in points)
        error.add_note(f'{name} node={_span(node)} body={_span(body)} '
                       f'before innermost filter={name == code.co_name and contains}')
    matches = state['matches']
    error.add_note(f'After innermost filter: {len(matches)} matches {list(map(_span, matches))}')


def _inventory(source, path=_PATH):
    try:
        return runtime.callable_inventory(source, path)
    except ValueError as error:
        _explain_join(error)
        raise


def _witness(sources, cache):
    """Observe actual cache acceptance: identical output can also come from a fallback."""
    events = []

    def observe(frame, event, result):
        if event == 'return' and frame.f_code is runtime._cached_inventory.__code__:
            events.append('accepted' if result is not None else 'miss')
        if event == 'call' and frame.f_code is runtime._runtime_inventory.__code__:
            events.append('compiled')

    previous = sys.getprofile()
    sys.setprofile(observe)
    try:
        witness = runtime.CallableWitness(sources, cache)
    finally:
        sys.setprofile(previous)
    return witness, events


class CallableInventoryTests(unittest.TestCase):
    def test_authored_callables_survive_field_annotations_and_class_decoration(self):
        expected = [
            'Library.authored:26:4',
            'Library.label:29:4',
            'Library.label.<locals>.<lambda>:30:15',
            'Library.label.<locals>.<lambda>.<locals>.<lambda>:30:23',
        ]
        for annotated, decorated in product((False, True), repeat=2):
            with self.subTest(annotated=annotated, decorated=decorated):
                rows = _inventory(_declaration(annotated, decorated))
                self.assertCountEqual([row['id'] for row in rows], expected)
                for row in rows:
                    line = '27' if row['id'] == 'Library.authored:26:4' else '30'
                    self.assertIn(line, row['body_lines'], row['id'])

    def test_published_skillcanvas_declaration_keeps_its_authored_methods(self):
        path = 'tools/skill-canvas/skillcanvas/sources.py'
        source = (Path(__file__).resolve().parents[3] / path).read_bytes().decode('utf-8')
        rows = _inventory(source, path)
        self.assertCountEqual(
            [row['id'] for row in rows if row['id'].startswith('Library.')],
            ['Library.url:34:4', 'Library.folders:38:4', 'Library.wants:42:4', 'Library.descends:47:4'],
        )

    def test_authored_annotate_is_a_callable_and_missing_authored_code_still_raises(self):
        source = 'class Manual:\n    def __annotate__(self):\n        return 42\n'
        self.assertEqual([row['id'] for row in _inventory(source)], ['Manual.__annotate__:2:4'])
        with self.assertRaisesRegex(ValueError, 'Incomplete or duplicate compiled callable inventory'):
            runtime.callable_inventory('if False:\n    def __annotate__(): pass\n', _PATH)

    def test_deferred_annotations_hit_the_physical_owner_with_and_without_cache(self):
        source = _declaration(True, False) + '''
def build():
    class Local:
        key: str
    return Local
'''
        sources = {_PATH: source}
        cache = runtime.inventory_cache(sources)
        self.assertIsNotNone(cache)
        results = []
        for mode, data in [('fresh', None), ('cached', cache)]:
            with self.subTest(mode=mode):
                witness, events = _witness(sources, data)
                self.assertEqual(events, ['accepted'] if data else ['miss', 'compiled'])
                namespace = {}
                with witness:
                    exec(compile(source, _PATH, 'exec'), namespace)
                    library = namespace['Library']
                    local = namespace['build']()
                    instance = library()
                    self.assertEqual(instance.authored(), '')
                    self.assertEqual(instance.label()(), '')
                    module_before = witness.module_rows()[0]['body_lines']['25']
                    by_id = {row['id']: row for row in witness.rows()}
                    build_before = by_id['build:32:0']['body_lines']['34']
                    self.assertEqual(library.__annotations__, {'key': str})
                    self.assertEqual(local.__annotations__, {'key': str})
                rows, modules = witness.rows(), witness.module_rows()
                self.assertGreater(modules[0]['body_lines']['25'], module_before)
                by_id = {row['id']: row for row in rows}
                self.assertGreater(by_id['build:32:0']['body_lines']['34'], build_before)
                self.assertEqual(modules[0]['execution_count'], 1)
                self.assertEqual({row['id']: row['execution_count'] for row in rows}, {
                    'Library.authored:26:4': 1,
                    'Library.label:29:4': 1,
                    'Library.label.<locals>.<lambda>:30:15': 1,
                    'Library.label.<locals>.<lambda>.<locals>.<lambda>:30:23': 1,
                    'build:32:0': 1,
                })
                results.append((rows, modules))
        if len(results) == 2:
            self.assertEqual(results[0], results[1])


if __name__ == '__main__':
    print(sys.implementation.name, runtime._compile_state(), flush=True)
    unittest.main()
