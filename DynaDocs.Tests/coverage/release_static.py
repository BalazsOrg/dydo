"""Judge a whole-tree static run by the files a change or a release touches (DR 068 G5).

Usage: python release_static.py --released TAG...
       python release_static.py --since REF [--stack NAME]

`code_check.py gate static` measures the whole tree first and is only a report here. A finding in a file changed
since REF or the last release fails this one. So does a type error in any file, one no file of this tree is named
in, and a stack that was not measured at this commit. `--stack` judges the one stack a CI job measured. The last
release is the newest of the published TAGs that this commit follows: a tag whose own release was refused is not
one, so what it was refused for stays in the comparison.
"""
import argparse
import json
import subprocess
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
RESULTS = "DynaDocs.Tests/coverage/results/adapters"
# A change can break the types of a file it does not touch, and that code does not compile.
ANYWHERE = {"typescript-build"}


def git(root, *args):
    return subprocess.run(["git", "-C", str(root), *args], check=True, capture_output=True, text=True,
                          encoding="utf-8").stdout


def last_release(root, released):
    """The newest published tag before this commit, never this commit's own; None when there is none."""
    before = git(root, "tag", "--merged", "HEAD^", "--list", "v*", "--sort=-version:refname").split()
    return next((tag for tag in before if tag in released), None)


def listed(root, *args):
    return {path for path in git(root, *args, "-z").split("\0") if path}


def static_stacks(root):
    manifest = json.loads((root / "DynaDocs.Tests/coverage/code_check.json").read_text(encoding="utf-8"))
    return [stack["name"] for stack in manifest["stacks"] if stack["capabilities"]["static"]["state"] == "configured"]


def strings(value):
    """Every string a finding holds, its paths among them, whatever its collector calls them."""
    if isinstance(value, str):
        return {value}
    if isinstance(value, dict):
        value = value.values()
    elif not isinstance(value, list):
        return set()
    return set().union(*map(strings, value))


def unmeasured(summary, commit):
    """Why the stack's summary is no measurement of this commit, or None."""
    if not summary.is_file():
        return "no static result"
    report = json.loads(summary.read_text(encoding="utf-8"))
    if report["candidate"]["commit"] != commit:
        return f"measured at {report['candidate']['commit']}, not at {commit}"
    if report["gaps"] or report["exitCode"] not in (0, 1):
        return f"incomplete: {json.dumps(report['gaps'])[:500]}"
    return None


def judge(root, since, stacks):
    """The findings that fail, those only reported, and the stacks nothing measured."""
    changed = listed(root, "diff", "--name-only", f"{since}...HEAD")
    tracked = listed(root, "ls-files")
    commit = git(root, "rev-parse", "HEAD").strip()
    failing, reported, missing = [], [], []
    for stack in stacks:
        summary = root / RESULTS / f"{stack}-static.json"
        reason = unmeasured(summary, commit)
        if reason:
            missing.append(f"{stack}: {reason}")
            continue
        for finding in json.loads(summary.read_text(encoding="utf-8"))["findings"]:
            named = strings(finding) & tracked
            fails = finding.get("gate") in ANYWHERE or not named or named & changed
            (failing if fails else reported).append(f"{stack}: {json.dumps(finding)[:400]}")
    return failing, reported, missing


def main(argv=None, root=ROOT):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    baseline = parser.add_mutually_exclusive_group(required=True)
    baseline.add_argument("--since", metavar="REF")
    baseline.add_argument("--released", nargs="*", metavar="TAG")
    parser.add_argument("--stack", metavar="NAME")
    args = parser.parse_args(argv)
    stacks = [name for name in static_stacks(root) if args.stack in (None, name)]
    if not stacks:
        print(f"No configured static stack is named {args.stack}.")
        return 2
    since = args.since or last_release(root, args.released)
    if since is None:
        print("No published release comes before this commit, so nothing says which files it changes.")
        return 2
    failing, reported, missing = judge(root, since, stacks)
    print(f"Static findings, by the files changed since {since}")
    for title, rows in (("Not measured", missing), ("Failing", failing),
                        ("Elsewhere, reported only", reported)):
        print(f"\n{title}: {len(rows)}", *rows, sep="\n  ")
    return 2 if missing else int(bool(failing))


if __name__ == "__main__":
    sys.exit(main())
