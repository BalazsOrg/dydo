"""The `clones` collector over a tree whose paths do not fit on one Windows command line (DYD-4242).

Spec: dydo/reference/coverage-tools-statics.md (Static collectors, the `clones` rows). jscpd is the real
pinned one. Windows starts no process whose command line passes 32,767 characters; every other system
gets the same limit here, so the row is red anywhere the paths go back on the command line."""
import subprocess
import unittest
from types import SimpleNamespace
from unittest import mock

from platform_fixtures import TOOLS, Scratch, write
import gate_clones
from gate_run import CommandLog

WINDOWS_COMMAND_LINE = 32_767
CLONE = ''.join(f'value_{line} = compute({line}, "row", total + {line}) * weight\n' for line in range(20))


def windows_run(command, **options):
    """subprocess.run under Windows' limit, with the error Python raises there."""
    if len(subprocess.list2cmdline(command)) >= WINDOWS_COMMAND_LINE:
        raise FileNotFoundError(2, 'The filename or extension is too long')
    return REAL_RUN(command, **options)


REAL_RUN = subprocess.run


class ClonesBeyondTheCommandLineTests(unittest.TestCase):
    def test_a_tree_too_long_for_one_command_line_is_measured_whole(self):
        """Job: trap: DYD-4242, the first release trial on Windows could not measure clones because every path was an argument"""
        scratch = Scratch(self)
        root = scratch.folder('repository')
        # The clone's two ends sit first and last, under names a shell or a glob would read apart.
        first, last = 'a [slug]/first é.py', 'z/last.py'
        filler = [f'm/{"n" * 90}_{index:03}.py' for index in range(360)]
        paths = [first, *filler, last]
        for path in paths:
            write(root / path, CLONE if path in (first, last) else 'x = 1\n')
        self.assertGreater(len(subprocess.list2cmdline(paths)), WINDOWS_COMMAND_LINE)
        output = scratch.path / 'output'
        runner = SimpleNamespace(root=root, output=output, coverage=TOOLS, log=CommandLog(root, output / 'commands'),
                                 inventory={'sources': [{'path': path, 'language': 'python'} for path in paths]},
                                 owns=lambda source: True)

        # The per-source proof starts jscpd once a file with one path each, which the limit never meets.
        def proof(_, source):
            return {'path': source['path'], 'language': 'python', 'standard_included': source['path'] in (first, last)}

        with mock.patch('gate_run.subprocess.run', windows_run), mock.patch.object(gate_clones, '_audit', proof):
            measured = gate_clones.collect_clones(runner)

        self.assertEqual([], measured['errors'])
        [finding] = measured['findings']
        self.assertEqual({first, last}, {fragment['path'] for fragment in finding['fragments']})
        self.assertEqual({'python': 2}, {name: row['sources'] for name, row in
                                         measured['facts']['batch']['data']['statistics']['formats'].items() if row['sources']})


if __name__ == '__main__':
    unittest.main()
