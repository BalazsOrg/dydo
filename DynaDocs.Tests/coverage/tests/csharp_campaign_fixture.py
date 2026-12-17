"""One C# campaign in a scratch checkout copy, run as run_tests.py runs it: `csharp_coverage.py --root
--result-root --extra-json`, with a copy of the fake `dotnet` (csharp_campaign_fake.py) alone on PATH.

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


# The stub's only source text: both paths arrive as environment data, never as shell source.
STUB = '#!/bin/sh\nexec "$FAKE_DOTNET_PYTHON" -I "$FAKE_DOTNET_SCRIPT" "$@"\n'


class Campaign:

    def __init__(self, test, stub_mode=0o755, temp_parent=None, **plan):
        folder = tempfile.TemporaryDirectory(dir=temp_parent)
        test.addCleanup(folder.cleanup)
        base = Path(folder.name).resolve()
        if os.pathsep in str(base):
            raise RuntimeError(f'the temp folder {base} holds {os.pathsep!r}, so it cannot sit on PATH; use another TMPDIR')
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
        self.fake, self.scratch = base / 'fake', base / 'bin'
        for path in (self.fake, self.scratch, base / 'home', base / 'tmp'):
            path.mkdir()
        shutil.copy2(FAKE, self.fake / FAKE.name)
        self.stub = self.scratch / 'dotnet'
        self.stub.write_text(STUB, encoding='utf-8')
        self.stub.chmod(stub_mode)
        (self.fake / 'scenario.json').write_text(json.dumps(plan), encoding='utf-8')
        self.results = self.root / 'dydo/_system/.local/csharp-campaign-results'
        # PATH is the scratch folder alone: a stub that cannot run is an error, never a fall-through
        # to an installed dotnet (DYD-3424). The shell and Python are named by absolute path.
        self.env = {'PATH': str(self.scratch), 'HOME': str(base / 'home'),
                    'TMPDIR': str(base / 'tmp'), 'LANG': 'C.UTF-8', 'PYTHONDONTWRITEBYTECODE': '1',
                    'FAKE_DOTNET_SCENARIO': str(self.fake / 'scenario.json'),
                    'FAKE_DOTNET_PYTHON': sys.executable, 'FAKE_DOTNET_SCRIPT': str(self.fake / FAKE.name)}
        if stub_mode & 0o100:
            self.probe()

    def probe(self):
        """Run the stub once, so a temp folder mounted noexec fails here, naming the fix."""
        try:
            probe = subprocess.run([str(self.stub), '--fixture-probe'], cwd=self.fake, env=self.env,
                                   capture_output=True, text=True, timeout=60)
        except OSError as error:
            raise RuntimeError(f'the fake dotnet at {self.stub} cannot run ({error}); use a TMPDIR '
                               'on a filesystem that allows execution') from error
        if probe.returncode != 0 or probe.stdout != 'fixture-probe\n':
            raise RuntimeError(f'the fake dotnet at {self.stub} did not answer its probe: {probe.stderr}')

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
