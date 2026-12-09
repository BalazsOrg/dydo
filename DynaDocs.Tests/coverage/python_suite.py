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


def main(argv):
    verdict, *arguments = argv
    result = unittest.main(module=None, argv=["python -m unittest", *arguments], exit=False).result
    code = 0 if result.wasSuccessful() and result.testsRun else 1
    Path(verdict).write_text(json.dumps({"exit": code}) + "\n", encoding="utf-8")
    return code


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:]))
