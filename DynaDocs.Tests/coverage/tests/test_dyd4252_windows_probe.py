"""TEMPORARY, DYD-4252: run the planted-program tests on hosted Windows. Removed before review."""
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]


@unittest.skipUnless(sys.platform == 'win32', 'a probe of hosted Windows')
class Probe(unittest.TestCase):
    def test_probe(self):
        tests = ROOT / 'DynaDocs.Tests/coverage/tests'
        files = [*sorted(map(str, tests.glob('animatic*.test.mjs'))), 'lint/structure/check-structure.test.mjs',
                 'skills/engineering/statechart/scripts/test/windows.test.ts']
        done = subprocess.run(['node', '--disable-warning=ExperimentalWarning', '--test', *files], cwd=ROOT,
                              capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=1500)
        lines = [f'exit {done.returncode}', *(done.stdout + done.stderr).splitlines()]
        # cmd.exe, which runs a voice command, with and without the switch that keeps it out of the current folder.
        with tempfile.TemporaryDirectory() as folder:
            Path(folder, 'planted.cmd').write_text('@echo PLANTED RAN', encoding='utf-8')
            for switch in ({}, {'NoDefaultCurrentDirectoryInExePath': '1'}):
                shell = subprocess.run('planted', shell=True, cwd=folder, env={**os.environ, **switch}, capture_output=True, text=True)
                lines.append(f'cmd.exe {switch}: exit {shell.returncode} {(shell.stdout + shell.stderr).strip()}')
        sys.stderr.write(''.join(f'PROBE {ascii(line)}\n' for line in lines))
        self.assertEqual(0, done.returncode)
