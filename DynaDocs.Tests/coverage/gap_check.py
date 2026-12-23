#!/usr/bin/env python3
"""The runner's old name, kept through 4.0.0: it runs code_check.py in this same process.

run_tests.py and coverage.yml still use this name.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.dont_write_bytecode = True

from code_check import ContractError, main, memory_cap  # noqa: E402

__all__ = ["ContractError", "main", "memory_cap"]

if __name__ == "__main__":
    sys.exit(main())
