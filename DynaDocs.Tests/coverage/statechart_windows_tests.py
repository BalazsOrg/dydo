"""Run the Windows statechart selection uninstrumented and require each selected case, by name, to pass.

Usage: statechart_windows_tests.py <tap-report>

statechart-platforms.json selects the tests that reach the statechart's Windows-native code. The run
writes a spec report to stdout and a TAP report to <tap-report>; it passes only when node passed and
the TAP report holds each selected name exactly once as a passing, unskipped test, and nothing else.
"""
import json
import shlex
import subprocess
import sys
from pathlib import Path

from statechart_platform import PACKAGE, load_selection, selected_tests, test_arguments


def run(tap, root=Path('.'), node=subprocess.run):
    """node's exit, or 1 when it passed but the TAP report does not show every selected name passing."""
    root, tap = Path(root).resolve(), Path(tap).resolve()
    selection = load_selection(root, 'windows')
    script = json.loads((root / PACKAGE / 'package.json').read_text(encoding='utf-8'))['scripts']['test']
    executable, *arguments = shlex.split(script)
    argv = [executable, '--test-reporter=spec', '--test-reporter-destination=stdout',
            '--test-reporter=tap', f'--test-reporter-destination={tap}',
            *test_arguments(arguments, selection, 'windows')]
    print(argv, flush=True)
    code = node(argv, cwd=root / PACKAGE).returncode
    try:
        verdict = selected_tests(tap, selection)
    except (OSError, ValueError) as error:
        print(f'{error}: {tap}', file=sys.stderr)
        return code or 1
    print(f"Each of the {verdict['total']} selected Windows statechart tests ran and passed, by name")
    return code


if __name__ == '__main__':
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    raise SystemExit(run(sys.argv[1]))
