"""Run `python -m unittest ARGS` and record the suite's own verdict before the process exits.

Usage: python -m python_suite VERDICT [unittest arguments]

The verdict file holds {"exit": 0} when tests ran and all passed, else {"exit": 1}. A measured
process can still exit nonzero after it, when its coverage measurement fails at shutdown; the
recorded verdict keeps that measurement failure apart from failed tests (DR 068 G1, DYD-2355).
"""
import json
import sys
import unittest
from pathlib import Path

# The exit of a suite whose tests failed and whose verdict could not be recorded. The campaigns that
# read a verdict record (python_coverage, csharp_coverage, javascript_coverage.cjs) take it as failed tests.
UNRECORDED_FAILURE = 3


def main(argv):
    verdict, *arguments = argv
    result = unittest.main(module=None, argv=["python -m unittest", *arguments], exit=False).result
    code = 0 if result.wasSuccessful() and result.testsRun else 1
    return record_verdict(verdict, code)


def record_verdict(verdict, code):
    """Records suite exit `code` at `verdict` and returns the process exit. A failure that cannot
    be recorded still reaches the campaign, as UNRECORDED_FAILURE on the exit (DYD-2498)."""
    try:
        Path(verdict).write_text(json.dumps({"exit": code}) + "\n", encoding="utf-8")
    except OSError as error:
        print(f"The suite verdict could not be recorded: {error}", file=sys.stderr)
        return UNRECORDED_FAILURE if code else code
    return code


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
