#!/usr/bin/env python3
"""Render current normalized static and coverage adapter summaries."""
import argparse
import json
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
DEFAULT = ROOT / "DynaDocs.Tests/coverage/results/adapters"


def _coverage_lines(collectors):
    # A summary without a report keeps its raw facts here, so not every value is a collector row.
    for collector in collectors.values():
        if not isinstance(collector, dict) or not isinstance(collector.get('facts'), dict):
            continue
        for module in collector['facts'].get('modules', []):
            if module.get('unmeasured'):
                continue
            rates = []
            for kind in ('lines', 'branches'):
                hits = module[kind]
                covered = sum(value > 0 for value in hits.values())
                percent = 100 * covered / len(hits) if hits else 100
                rates.append(f'{kind} {covered}/{len(hits)} ({percent:.1f}%)')
            yield f"  {module['path']}: {', '.join(rates)} (report only)"


def render(summary):
    complete = "complete" if summary["measurementComplete"] else "incomplete"
    lines = [f"{summary['stack']} {summary['gate']}: exit {summary['exitCode']} ({complete})"]
    if summary['gate'] == 'coverage':
        lines.extend(_coverage_lines(summary.get('collectors', {})))
    for finding in summary["findings"]:
        member = f" [{finding['member']}]" if finding.get("member") else ""
        lines.append(f"  {finding['gate']}: {finding.get('path', '<project>')}{member}")
    for gap in summary["gaps"]:
        lines.append(f"  gap: {gap.get('collector', '<collector>')}: {gap.get('message', gap.get('reason', 'missing evidence'))}")
    for note in summary.get("notes", []):
        where = note.get("path") or ", ".join(note.get("sources", [])) or "<collector>"
        lines.append(f"  note: {note.get('collector', '<collector>')}: {where}: {note.get('message', 'not measured')}")
    return "\n".join(lines)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("paths", nargs="*", type=Path)
    args = parser.parse_args()
    paths = args.paths or sorted(DEFAULT.glob("*.json"))
    if not paths:
        print("No adapter summaries found")
        return 2
    code = 0
    for path in paths:
        try:
            summary = json.loads(path.read_text(encoding="utf-8"))
            print(render(summary))
            code = max(code, summary["exitCode"])
        except (OSError, ValueError, KeyError, TypeError) as error:
            print(f"invalid summary {path}: {error}")
            code = 2
    return code


if __name__ == "__main__":
    raise SystemExit(main())
