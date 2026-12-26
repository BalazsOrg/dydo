#!/usr/bin/env python3
"""Copy the canonical project runner to its derived example folder."""
import argparse
import os
import tempfile
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
RUNNER_FILES = ("code_check.py", "code_check_manifest.py", "code_check_memory.py", "code_check_rows.py")
SOURCE_FOLDER = "DynaDocs.Tests/coverage"
EXAMPLE_FOLDER = "dydo/reference/code-check-example"


def differs(source, target):
    return not target.is_file() or target.read_bytes() != source.read_bytes()


def write(source, target):
    target.parent.mkdir(parents=True, exist_ok=True)
    descriptor, temporary = tempfile.mkstemp(prefix=target.name + ".", suffix=".tmp", dir=target.parent)
    try:
        with os.fdopen(descriptor, "wb") as stream:
            stream.write(source.read_bytes())
            stream.flush()
            os.fsync(stream.fileno())
        Path(temporary).replace(target)
    except BaseException:
        Path(temporary).unlink(missing_ok=True)
        raise


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", type=Path, default=ROOT / SOURCE_FOLDER, help="the canonical runner's folder")
    parser.add_argument("--target", type=Path, default=ROOT / EXAMPLE_FOLDER, help="the example's folder")
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    pairs = [(args.source.resolve() / name, args.target.resolve() / name) for name in RUNNER_FILES]
    missing = [source for source, _ in pairs if not source.is_file()]
    if missing:
        print("canonical runner is missing:", *missing)
        return 2
    changed = [(source, target) for source, target in pairs if differs(source, target)]
    if args.check:
        for _, target in changed:
            print(f"derived runner differs: {target}")
        return 2 if changed else 0
    for source, target in changed:
        write(source, target)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
