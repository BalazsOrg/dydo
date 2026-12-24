"""TEMPORARY, DYD-4242: run the release's Node suite on hosted Windows. Removed before review."""
import subprocess
import sys
import unittest
from pathlib import Path


@unittest.skipUnless(sys.platform == 'win32', 'a probe of hosted Windows')
class Probe(unittest.TestCase):
    def test_probe(self):
        done = subprocess.run(['node', 'DynaDocs.Tests/coverage/node_tests.cjs'], cwd=Path(__file__).resolve().parents[3],
                              capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=1200)
        lines = [line for line in done.stdout.splitlines() if 'win-x64' in line or 'shim' in line or '\u2139' in line]
        sys.stderr.write(''.join(f'PROBE {ascii(line)}\n' for line in [f'exit {done.returncode}', *lines]))
        self.assertEqual(0, done.returncode, done.stdout[-4000:])
