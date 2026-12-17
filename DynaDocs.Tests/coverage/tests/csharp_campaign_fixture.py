"""One C# campaign in a scratch checkout copy, run as run_tests.py runs it: `csharp_coverage.py --root
--result-root --extra-json`, with the fake `dotnet` (csharp_campaign_fake.py) first on a scratch PATH.

The fake is a POSIX shell stub, so these rows run off Windows only (DYD-3414); DYD-3378 asks for no
Windows proof. The environment is built from nothing: no HOME, XDG, BASH_ENV, proxy, git, NuGet or
dotnet variable of the runner's reaches the campaign."""
import json
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

TOOLS = Path(__file__).resolve().parents[1]
FAKE = Path(__file__).with_name('csharp_campaign_fake.py')
POSIX_ONLY = unittest.skipIf(sys.platform == 'win32', 'the fake dotnet is a POSIX shell stub (DYD-3414)')
COVERAGE_FILTER = 'FullyQualifiedName!~Fixture.ReleaseProof'
PROOF_MAP = {'schema': 1, 'decision': 'fixture', 'trait': 'fixture', 'releaseFilter': 'FullyQualifiedName~Fixture',
             'coverageFilter': COVERAGE_FILTER, 'assembly': 'fixture', 'laneCheck': 'Fixture.Lane.Check',
             'proofs': [{'proof': 'Fixture.ReleaseProof.P', 'lane': 'Release', 'cases': 1,
                         'assertions': ['a'], 'witness': 'Fixture.Witness.W'}]}
PROJECT_FILES = ('DynaDocs.sln', 'DynaDocs.csproj', 'DynaDocs.Tests/DynaDocs.Tests.csproj',
                 'DynaDocs.Tests/coverage/metrics/GateMetrics.csproj')
ALIASES = ('bin/Debug/net10.0/dydo.dll', 'DynaDocs.Tests/bin/Debug/net10.0/dydo.dll',
           'DynaDocs.Tests/bin/Debug/net10.0/DynaDocs.Tests.dll',
           'DynaDocs.Tests/coverage/metrics/bin/Debug/net10.0/GateMetrics.dll')
SOURCE = 'class A { void G() { } }\n'


class Campaign:

    def __init__(self, test, **plan):
        folder = tempfile.TemporaryDirectory()
        test.addCleanup(folder.cleanup)
        base = Path(folder.name).resolve()
        if os.pathsep in str(base) or "'" in str(base) or "'" in sys.executable:
            raise RuntimeError(f'the temp folder {base} cannot sit on PATH or in a shell quote; use another TMPDIR')
        self.root = base / 'repo'
        tools = self.root / 'DynaDocs.Tests/coverage'
        tools.mkdir(parents=True)
        for source in TOOLS.glob('*.py'):
            shutil.copy2(source, tools / source.name)
        (tools / 'release-proofs.json').write_text(json.dumps(PROOF_MAP), encoding='utf-8')
        for project in PROJECT_FILES:
            (self.root / project).parent.mkdir(parents=True, exist_ok=True)
            (self.root / project).write_text('<Project />\n', encoding='utf-8')
        if plan.get('maintained'):
            (self.root / 'src').mkdir()
            (self.root / 'src/A.cs').write_text(SOURCE, encoding='utf-8')
        self.fake, scratch = base / 'fake', base / 'bin'
        for path in (self.fake, scratch, base / 'home', base / 'tmp'):
            path.mkdir()
        dotnet = scratch / 'dotnet'
        dotnet.write_text(f"#!/bin/sh\nexec '{sys.executable}' -I '{FAKE}' \"$@\"\n", encoding='utf-8')
        dotnet.chmod(0o755)
        (self.fake / 'scenario.json').write_text(json.dumps(plan), encoding='utf-8')
        self.results = self.root / 'dydo/_system/.local/csharp-campaign-results'
        self.env = {'PATH': os.pathsep.join([str(scratch), '/usr/bin', '/bin']), 'HOME': str(base / 'home'),
                    'TMPDIR': str(base / 'tmp'), 'LANG': 'C.UTF-8', 'PYTHONDONTWRITEBYTECODE': '1',
                    'FAKE_DOTNET_SCENARIO': str(self.fake / 'scenario.json')}

    def run(self, extra=(), denominator=False):
        argv = [sys.executable, str(self.root / 'DynaDocs.Tests/coverage/csharp_coverage.py'), '--root', str(self.root),
                '--result-root', str(self.results), '--extra-json', json.dumps(list(extra))]
        self.result = subprocess.run([*argv, *(['--denominator'] if denominator else [])], cwd=self.root,
                                     env=self.env, capture_output=True, text=True, timeout=300)
        return self.result.returncode

    def calls(self, kind=None):
        log = self.fake / 'calls.jsonl'
        if not log.is_file():
            return []
        rows = [json.loads(line)['argv'] for line in log.read_text(encoding='utf-8').splitlines()]
        kinds = {'build': lambda a: a[:1] == ['build'], 'test': lambda a: a[:1] == ['test'],
                 'prepare': lambda a: a[:4] == ['tool', 'run', 'altcover', '--'] and a[4:5] != ['runner'],
                 'runner': lambda a: a[:5] == ['tool', 'run', 'altcover', '--', 'runner']}
        return rows if kind is None else [row for row in rows if kinds[kind](row)]

    def dll(self, alias):
        return json.loads((self.root / alias).read_text(encoding='utf-8'))

    def originals(self):
        """Each built output's bytes as the fake's prepare first saw them, before instrumenting."""
        return json.loads((self.fake / 'state.json').read_text(encoding='utf-8'))['files']

    def evidence(self, name):
        return json.loads((self.results / name).read_text(encoding='utf-8'))

    def joined_modules(self):
        return {module['path']: module for module in self.evidence('joined.json')['modules']}
