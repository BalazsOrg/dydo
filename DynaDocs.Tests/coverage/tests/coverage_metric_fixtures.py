"""Shared fixtures of the coverage-metric tests (test_coverage_metric.py, test_coverage_notes.py,
test_coverage_verdicts.py, test_coverage_union.py): an adapter run directory, a node collector
report, the JavaScript join driver, and the environment their child processes get."""
import json
import os
import sys
from pathlib import Path
from unittest import mock

TOOLS = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(TOOLS))
ROOT = TOOLS.parents[1]
CANDIDATE = {'commit': 'c0ffee', 'dirty': False, 'sourceFingerprint': 'f'}
# Each names a destination a child would write to outside its case (DYD-3555 round 4): Git's
# repository and work tree, Node's coverage dumps, Python's bytecode cache.
ESCAPING = ('NODE_V8_COVERAGE', 'PYTHONPYCACHEPREFIX')
# What a child needs to start on each platform: the only variables a bounded child inherits.
PLATFORM = ('PATH', 'PATHEXT', 'SYSTEMROOT', 'SYSTEMDRIVE', 'WINDIR', 'COMSPEC', 'LANG', 'LC_ALL', 'LC_CTYPE')
# Every place a child keeps its home, configuration, caches or temporary files.
DESTINATIONS = ('HOME', 'USERPROFILE', 'APPDATA', 'LOCALAPPDATA', 'XDG_CONFIG_HOME', 'XDG_CACHE_HOME',
                'XDG_DATA_HOME', 'XDG_STATE_HOME', 'TMPDIR', 'TEMP', 'TMP')


def child_environment():
    """The caller's environment for a Python child that must keep its measurement channels, without the
    variables that would send its writes outside the case: every GIT_* variable and ESCAPING. Children
    write no bytecode at all."""
    environment = {key: value for key, value in os.environ.items()
                   if not key.startswith('GIT_') and key not in ESCAPING}
    environment['PYTHONDONTWRITEBYTECODE'] = '1'
    return environment


def bounded_environment(case):
    """A Git or Node child's environment, built from nothing (DYD-3562 round 5): the caller's PLATFORM
    variables, and each of DESTINATIONS a fresh folder under the case folder `case`. No inherited Git
    configuration, receipt, cache or coverage destination reaches the child; system Git configuration
    is off. A child's own deliberate destinations, such as a campaign's dump folder, are its to set."""
    environment = {key: os.environ[key] for key in PLATFORM if key in os.environ}
    for key in DESTINATIONS:
        folder = Path(case) / 'child-environment' / key.lower()
        folder.mkdir(parents=True, exist_ok=True)
        environment[key] = str(folder)
    environment.update({'GIT_CONFIG_NOSYSTEM': '1', 'PYTHONDONTWRITEBYTECODE': '1'})
    return environment


def _module(path, cognitive=1, lines=None, methods=None):
    lines = {'1': 1, '2': 0} if lines is None else lines
    if methods is None:
        methods = [{'id': f'{path}::f', 'cc': 1, 'cognitive': cognitive, 'parameters': 1,
                    'covered': 1, 'total': 2, 'constructor': False}]
    return {'path': path, 'language': 'javascript', 'executable': True,
            'lines': lines, 'branches': {}, 'methods': methods}


class _Run:
    """An adapter run directory laid out as gate_adapter.main lays it out."""

    def __init__(self, folder):
        self.output = Path(folder) / 'results'
        self.run = self.output / 'assurance' / 'run-1'
        self.run.mkdir(parents=True)
        self.raw = self.run / 'raw-1'
        self.inventory = self.run / 'inventory.json'

    def write_inventory(self, sources, projects=()):
        self.inventory.write_text(json.dumps({'schema': 1, 'sources': sources, 'projects': list(projects)}),
                                  encoding='utf-8')

    def publish(self, stack, report):
        from gate_adapter import publish
        summary = self.output / 'adapters' / f'{stack}-coverage.json'
        exit_code = publish(summary, self.run, stack, 'coverage', report, CANDIDATE, self.inventory)
        return exit_code, json.loads(summary.read_text(encoding='utf-8'))


def _node_report(run, sources, modules):
    """The node collector's report, its campaign measuring `modules` and passing its suite."""
    import gate_adapter
    run.write_inventory([{'path': path, 'language': 'javascript', 'role': 'target'} for path in sources])

    def campaign(_argv, _cwd):
        run.raw.mkdir()
        (run.raw / 'joined.json').write_text(json.dumps({'modules': modules}), encoding='utf-8')
        return 0

    with (mock.patch.object(gate_adapter, 'run_coverage_command', side_effect=campaign),
          mock.patch('inventory.git_file_state', return_value=([], [])),
          mock.patch('gate_collect.repository_inputs', return_value={'facts': {}, 'errors': []})):
        return gate_adapter.collect_node_coverage(ROOT, run.raw, run.inventory, 'f')


_JS_JOIN_DRIVER = """const { join } = require(process.argv[2]);
const metrics = { moduleMetrics: () => ({}), analyze: () => ({ methods: [
  { id: 'f', start: 0, end: 15, line: 1, column: 0, end_line: 1, end_column: 15 }] }) };
process.stdout.write(JSON.stringify(join(process.argv[3], process.argv[4], JSON.parse(process.argv[5]), metrics)));
"""
