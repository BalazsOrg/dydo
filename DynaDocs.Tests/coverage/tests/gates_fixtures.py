"""A scratch repository and a child driver for the static collector rows (DYD-3380).

Each case writes the files it needs into a fresh Git repository under its own scratch folder. `collect`
then runs the named collectors the way a static row does: in a child Python process whose environment is
built from nothing (platform_fixtures.Scratch: the runner's PATH behind the case's stand-in programs, a
scratch HOME and TMPDIR, no global or system git config). The child builds the adapter's own collector
table (`gate_adapter._stack_methods`) for the stack, runs native test discovery and the source inventory
first, as the adapter does, and judges the named collectors through `gate_run.collect_all`. So a raised
error becomes the gap row the adapter publishes, and the exit is the row's (0 pass, 1 finding, 2 gap).

The native tools a collector starts (`dotnet`, `node`, `pnpm`, the static-gate interpreter) are stand-ins
the case writes; none is the real tool, so no row builds, downloads or takes the gate lock. Linux only."""
import hashlib
import json
import os
import subprocess
import sys
import unittest

from platform_fixtures import TOOLS, Scratch, write, write_program

DRIVER = r'''
import json, sys
tools, root, output, request = sys.argv[1:]
sys.path.insert(0, tools)
request = json.loads(request)
sys.path[1:1] = request.get('sys_path', [])
from gate_adapter import _stack_methods
from gate_collect import Collectors
from gate_discovery import ordinary_discovery
from gate_run import collect_all
collector = Collectors(root, output)
collector.stack = request['stack']
collector.discovery = ordinary_discovery(collector.root, collector.paths)
collector.project_rows = request.get('projects', [])
methods = _stack_methods(collector, request['stack'])
if 'source-inventory' not in request['collectors']:
    collector.source_inventory()
names = request['collectors']
print(json.dumps(collect_all({name: methods[name] for name in names}, names)))
'''


class Repository:
    """One case's scratch repository and the stand-ins its collectors start."""

    def __init__(self, case):
        self.scratch = Scratch(case)
        self.root = self.scratch.folder('repository')
        self.output = self.scratch.path / 'output'
        self.driver = write(self.scratch.path / 'driver.py', DRIVER)

    def write(self, relative, text):
        return write(self.root / relative, text)

    def program(self, name, body):
        return self.scratch.program(name, body)

    def interpreter(self, body):
        """The static-gate interpreter the Python collectors start, `.static-gates/python/bin/python`."""
        return write_program(self.root / '.static-gates/python/bin/python', body)

    def commit(self):
        return self.scratch.commit(self.root)

    def collect(self, stack, *collectors, projects=None, sys_path=()):
        """The judged rows of `collectors` on `stack`, committed first, and the child's exit."""
        if not (self.root / '.git').exists():
            self.commit()
        request = {'stack': stack, 'collectors': list(collectors), 'projects': projects or [],
                   'sys_path': [str(path) for path in sys_path]}
        child = subprocess.run([sys.executable, '-E', '-s', str(self.driver), str(TOOLS), str(self.root),
                                str(self.output), json.dumps(request)], cwd=self.scratch.path,
                               env=self.scratch.environment(), capture_output=True, text=True, timeout=300)
        if child.returncode:
            raise AssertionError(f'the collector driver failed:\n{child.stdout}{child.stderr}')
        return Judged(json.loads(child.stdout))


class Judged:
    """`collect_all`'s answer: each row by its collector name, and the run's exit."""

    def __init__(self, answer):
        self.answer = answer
        self.exit = answer['exit_code']

    def __getitem__(self, name):
        return self.answer['collectors'][name]

    def gates(self, name):
        return [finding['gate'] for finding in self[name]['findings']]

    def messages(self, name):
        return [error['message'] for error in self[name]['errors']]


# For the rows whose collector starts a stand-in (`Repository.program` or `.interpreter`): each is a script
# /bin/sh starts, so off POSIX the collector cannot start it. Every other row runs on Windows too.
SHELL_STAND_INS = unittest.skipUnless(os.name == 'posix', 'its stand-in tool is a script that /bin/sh starts; '
                                                          'Windows is not tested (16 Dec ruling)')


class Case(unittest.TestCase):
    def repository(self):
        return Repository(self)


def git_blob(data):
    """Git's blob hash of `data`, the identity a PROVENANCE line pins."""
    return hashlib.sha1(b'blob %d\0' % len(data) + data).hexdigest()


def provenance(commit, blobs):
    """A PROVENANCE.md pinning `commit` and listing `blobs`, {skill-relative path: blob}."""
    lines = '\n'.join(f'{blob}  {path}' for path, blob in blobs.items())
    return f'Pinned at commit `{commit}`.\n\n```upstream-blobs\n{lines}\n```\n'
