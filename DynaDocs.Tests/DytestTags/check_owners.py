"""Check DYTEST discovery against the registry and, optionally, a fresh full run."""
from collections import Counter
import json
from pathlib import Path
import sys


def problems(discovery, profile):
    if not discovery["complete"]:
        yield "Incomplete discovery: " + ", ".join(discovery["unknown_reasons"])
    registry = {row["id"] for row in profile["registry"]}
    seen = set()
    for test in discovery["tests"]:
        seen.add(test["route"])
        method = test["id"].partition("::")[0]
        if test.get("refused"):
            yield f'{test["file"]} {method}: {test["refused"]}'
        if len(test["owners"]) != 1:
            yield f'{test["file"]} {method}: expected one Feature, got {test["owners"]}'
        for owner in set(test["owners"]) - registry:
            yield f'{test["file"]} {method}: unknown Feature {owner}'
    for route in {"dotnet", "analyzers"} - seen:
        yield f"{route}: no cases discovered"


def compare_full(discovery, result):
    if not result["requested_full"] or not result["executed"]["complete"]:
        yield "Expected a complete --full execution"
    actual = {(row["route"], row["id"]): row for row in result["executed"]["observed"]}
    skipped = Counter()
    for test in discovery["tests"]:
        row = actual.pop((test["route"], test["id"]), None)
        if row is None or row["version"] != test["version"]:
            yield f'{test["id"]}: missing or stale result'
        elif row["outcome"] == "skipped":
            owner = ", ".join(test["owners"])
            skipped[owner] += test.get("cases", 1)
            print(f'{owner} skipped {test["id"]}')
        elif row["outcome"] != "passed":
            yield f'{test["id"]}: {row["outcome"]}'
    for _, name in actual:
        yield f"{name}: result outside discovery"
    for owner, count in sorted(skipped.items()):
        print(f"{owner}: {count} skipped")
    if result["status"] != "passed":
        yield f'DYTEST reported {result["status"]}'


def main():
    if len(sys.argv) not in (2, 3):
        sys.exit("Usage: check_owners.py discovery.json [full-result.json]")
    profile = json.loads(Path("dytest.profile.json").read_bytes())
    discovery = json.loads(Path(sys.argv[1]).read_bytes())
    errors = set(problems(discovery, profile))
    if len(sys.argv) == 3:
        errors.update(compare_full(discovery, json.loads(Path(sys.argv[2]).read_bytes())))
    for error in sorted(errors):
        print(error, file=sys.stderr)
    cases = sum(row.get("cases", 1) for row in discovery["tests"])
    print(f"{cases} native cases discovered, {len(errors)} problems")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
