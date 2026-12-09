#!/usr/bin/env python3
"""One platform leg of the manual Coverage workflow: `gap_check.py report coverage --stack STACK`.

Coverage is a metric, not a gate (DR 068 G1, DYD-2355): failed tests (exit 1) and an interruption
(exit 130) make the leg's job red. Exit 2 means the run produced no complete report. It turns green,
for the platform union to note, only when the adapter summary this run wrote records, through the
manifest's own `suiteVerdict`, that the suite ran and passed. A summary that is missing, stale,
unreadable or silent about the suite keeps exit 2 red: the tests are not shown to have passed.
"""
import argparse
import json
import subprocess
import sys
from pathlib import Path

from gap_check import ContractError, failure_finding, read_manifest, walk

FACADE = Path(__file__).resolve().with_name('gap_check.py')
MANIFEST = FACADE.with_suffix('.json')
ROOT = FACADE.parents[2]
NO_REPORT = 2


def _summary(stack):
    """The stack's coverage summary path and its suite verdict declaration; None for either it lacks."""
    try:
        for entry in read_manifest(MANIFEST)['stacks']:
            if entry.get('name') == stack:
                coverage = entry['capabilities']['coverage']
                required = [item['path'] for item in coverage.get('artifacts', []) if item['required']]
                return (ROOT / required[0] if len(required) == 1 else None), coverage.get('suiteVerdict')
    except (ContractError, KeyError, TypeError, AttributeError):
        pass  # The facade reports a malformed manifest itself; no summary can show a passing suite.
    return None, None


def _read(path):
    try:
        return path.read_bytes()
    except (OSError, AttributeError):
        return None


def suite_passed(summary, declaration):
    """Whether these summary bytes record that the suite ran and passed, by the manifest's declaration."""
    if summary is None or not isinstance(declaration, dict):
        return False
    try:
        report = json.loads(summary.decode('utf-8'))
        exit_value = walk(report, declaration['exit'])
        return type(exit_value) is int and exit_value == 0 and failure_finding(report, declaration['failure']) is None
    except (UnicodeError, ValueError, KeyError, IndexError, TypeError, AttributeError):
        return False


def leg_exit(code, passed):
    """The job's exit for the facade's: exit 2 is green only beside a recorded passing suite."""
    return 0 if code == NO_REPORT and passed else code


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--stack', required=True)
    args = parser.parse_args(argv)
    path, declaration = _summary(args.stack)
    before = _read(path)
    code = subprocess.run([sys.executable, str(FACADE), 'report', 'coverage', '--stack', args.stack],
                          check=False).returncode
    after = _read(path)
    passed = after is not None and after != before and suite_passed(after, declaration)
    exit_code = leg_exit(code, passed)
    if code == NO_REPORT and passed:
        print(f'::notice::{args.stack} produced no complete coverage report (exit 2) after its suite passed; '
              'the platform union notes it')
    elif code == NO_REPORT:
        print(f'::error::{args.stack} produced no complete coverage report (exit 2), and its summary does not '
              'show a passing suite; the leg stays red')
    return exit_code


if __name__ == '__main__':
    raise SystemExit(main())
