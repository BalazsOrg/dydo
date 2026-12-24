"""TEMPORARY, DYD-4242: run the release's failing commands on hosted Windows. Removed before review."""
import base64
import os
import subprocess
import sys
import tempfile
import threading
import time
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
ZIP = ('UEsDBBQAAAAAAAAAIVz2yRSqDgAAAA4AAAAIAAAAZHlkby5leGViaW5hcnkgZml4dHVyZVBLAQIUAxQAAAAAAAAAIVz2yRSqDgAAAA4AAAAI'
       'AAAAAAAAAAAAAACAAQAAAABkeWRvLmV4ZVBLBQYAAAAAAQABADYAAAA0AAAAAAA=')
CLASSES = ('Integration.Archive', 'GuardHookLift', 'GuardShellNudgeOrderTests', 'ViewerPackTests',
           'DotnetMemberOrderFixTests', 'MasterRouteTests')


def say(text):
    with threading.Lock():
        sys.stderr.write(''.join(f'PROBE {line}\n' for line in text.splitlines()))
        sys.stderr.flush()


def run(name, command, tail=60, timeout=2400, **options):
    started = time.monotonic()
    try:
        done = subprocess.run(command, capture_output=True, text=True, encoding='utf-8', errors='replace',
                              timeout=timeout, **{'cwd': ROOT, **options})
        code, output = done.returncode, done.stdout + done.stderr
    except subprocess.TimeoutExpired as error:
        code, output = 'TIMEOUT', str(error)
    say(f'== {name}: exit {code} after {time.monotonic() - started:.1f}s\n' + '\n'.join(output.splitlines()[-tail:]))
    return code


def powershell():
    """What the zip test's child waits for: the same command and environment, one thing changed at a time."""
    system = Path(os.environ['SystemRoot']) / 'System32'
    for name, flags, own_homes, script in (
            ('start only', [], True, 'exit'),
            ('as the test runs it, 1st', [], True, None),
            ('as the test runs it, 2nd', [], True, None),
            ('-NoProfile', ['-NoProfile', '-NonInteractive'], True, None),
            ("the user's own APPDATA", [], False, None)):
        with tempfile.TemporaryDirectory(prefix='dydo package-') as folder:
            env = {'HOME': folder, 'USERPROFILE': folder, 'TMP': folder, 'TEMP': folder, 'TMPDIR': folder,
                   'SystemRoot': os.environ['SystemRoot'],
                   'PATH': f"{system};{system / 'WindowsPowerShell' / 'v1.0'}"}
            for home in ('APPDATA', 'LOCALAPPDATA'):
                env[home] = folder if own_homes else os.environ[home]
            archive = Path(folder) / 'dydo.zip'
            archive.write_bytes(base64.b64decode(ZIP))
            command = script or f"Expand-Archive -Path '{archive}' -DestinationPath '{folder}' -Force"
            run('powershell ' + name, [str(system / 'WindowsPowerShell/v1.0/powershell.exe'), *flags, '-Command', command],
                timeout=180, cwd=folder, env=env, stdin=subprocess.DEVNULL)


@unittest.skipUnless(sys.platform == 'win32', 'a probe of hosted Windows')
class Probe(unittest.TestCase):
    def test_probe(self):
        powershell()
        codes = {'node': run('node suite', ['node', 'DynaDocs.Tests/coverage/node_tests.cjs'], tail=70)}

        def static():
            code = run('node static', [sys.executable, 'DynaDocs.Tests/coverage/gate_adapter.py', '--stack', 'node', '--gate', 'static'], tail=15)
            judged = run('release gate', [sys.executable, 'DynaDocs.Tests/coverage/release_static.py', '--since', 'v3.6.0', '--stack', 'node'])
            codes['static'] = code or judged

        def dotnet():
            wanted = '|'.join(f'FullyQualifiedName~{name}' for name in CLASSES)
            codes['dotnet'] = run('dotnet', ['dotnet', 'test', 'DynaDocs.Tests/DynaDocs.Tests.csproj', '--filter', wanted], tail=150)

        lanes = [threading.Thread(target=lane) for lane in (static, dotnet)]
        for lane in lanes:
            lane.start()
        for lane in lanes:
            lane.join()
        self.assertEqual({'node': 0, 'static': 0, 'dotnet': 0}, codes)
