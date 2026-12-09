#!/usr/bin/env python3
"""One platform leg of the manual Coverage workflow: `gap_check.py report coverage --stack STACK`.

Coverage is a metric, not a gate (DR 068 G1, DYD-2355): only the leg's failed tests (exit 1) or an
interruption (exit 130) make its job red. A leg that produced no report (exit 2) still uploads its
evidence, and the union notes the missing report.
"""
import argparse
import subprocess
import sys
from pathlib import Path

FACADE = Path(__file__).resolve().with_name('gap_check.py')
NO_REPORT = 2


def leg_exit(code):
    """The job's exit for the facade's: every code but 'no report' keeps its meaning."""
    return 0 if code == NO_REPORT else code


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--stack', required=True)
    args = parser.parse_args(argv)
    code = subprocess.run([sys.executable, str(FACADE), 'report', 'coverage', '--stack', args.stack],
                          check=False).returncode
    if code == NO_REPORT:
        print(f'::notice::{args.stack} produced no coverage report (exit 2); the platform union notes it')
    return leg_exit(code)


if __name__ == '__main__':
    raise SystemExit(main())
