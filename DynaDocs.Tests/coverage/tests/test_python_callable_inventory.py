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
    root = compile(state['tree'], _PATH, 'exec', dont_inherit=True)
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
                try:
                    rows = runtime.callable_inventory(_declaration(annotated, decorated), _PATH)
                except ValueError as error:
                    _explain_join(error)
                    raise
                self.assertCountEqual([row['id'] for row in rows], expected)
                for row in rows:
                    line = '27' if row['id'] == 'Library.authored:26:4' else '30'
                    self.assertIn(line, row['body_lines'], row['id'])


if __name__ == '__main__':
    print(sys.implementation.name, runtime._compile_state(), flush=True)
    unittest.main()
