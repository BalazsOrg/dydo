"""What a two-platform coverage union may refuse, and what it only notes.

Coverage is a metric, not a gate (DR 068 G1, DYD-2355). A union combines one commit's Linux and Windows
coverage reports. It refuses reports that do not belong to one clean commit, and it fails when a platform's
own tests failed. A missing, partial or gapped platform report, and a portion that does not match the
source-derived partition, are notes in the union output.
"""
import json
from pathlib import Path
import subprocess
import sys

PLATFORMS = ('linux', 'windows')
# A report shaped other than the reader expects is an unusable measurement, never a refusal.
REPORT_DEFECTS = (ValueError, KeyError, TypeError, AttributeError, IndexError)
SOURCE_DEFECTS = (*REPORT_DEFECTS, OSError, subprocess.CalledProcessError)


class ForeignReports(ValueError):
    """The platform reports do not belong to one clean commit, the checkout's own."""


def note(platform, message):
    return {'platform': platform, 'message': message}


def load_reports(linux, windows):
    """Each platform's report, or None when it is missing; an unreadable one is also a note."""
    reports, notes = {}, []
    for platform, path in zip(PLATFORMS, (linux, windows)):
        reports[platform] = None
        try:
            reports[platform] = json.loads(Path(path).read_text(encoding='utf-8'))
        except FileNotFoundError:
            pass
        except (OSError, ValueError) as error:
            notes.append(note(platform, f'unreadable platform report {path}: {error}'))
    return reports, notes


def clean_checkout(root, commit):
    root = Path(root).resolve()
    head = subprocess.check_output(['git', 'rev-parse', 'HEAD'], cwd=root, text=True).strip()
    toplevel = subprocess.check_output(['git', 'rev-parse', '--show-toplevel'], cwd=root, text=True).strip()
    dirty = subprocess.check_output(['git', 'status', '--porcelain'], cwd=root)
    if head != commit or dirty or Path(toplevel).resolve() != root:
        raise ForeignReports('Platform union requires the clean pinned checkout')


def union_commit(reports, root):
    """The one clean commit every present report measured, which the checkout must be; None without reports."""
    commits = set()
    for platform, report in reports.items():
        if report is None:
            continue
        try:
            candidate = report['candidate']
            commit, dirty = candidate['commit'], candidate['dirty']
        except REPORT_DEFECTS as error:
            raise ForeignReports(f'The {platform} report names no candidate commit') from error
        if dirty is not False or not commit:
            raise ForeignReports(f'The {platform} report did not measure a clean commit')
        commits.add(commit)
    if len(commits) > 1:
        raise ForeignReports('Platform reports measured different candidates')
    commit = next(iter(commits), None)
    if commit is not None:
        clean_checkout(root, commit)
    return commit


LISTED = ('findings', 'gaps', 'notes')


def _listed(report, key):
    """A report's list field: absent is empty, anything but a list is malformed (None)."""
    value = report.get(key, [])
    return value if isinstance(value, list) else None


def tests_failed(report):
    return any(isinstance(finding, dict) and finding.get('gate') == 'functional'
               for finding in _listed(report, 'findings') or [])


def report_notes(report, platform):
    """What one same-commit platform report did not measure, or could not say: never a failure."""
    notes = [note(platform, f'the report\'s {key} field is not a list') for key in LISTED
             if _listed(report, key) is None]
    for item in (*(_listed(report, 'gaps') or []), *(_listed(report, 'notes') or [])):
        message = item.get('message', 'measurement gap') if isinstance(item, dict) else item
        notes.append(note(platform, str(message)))
    if report.get('exitCode') == 2 and not _listed(report, 'gaps'):
        notes.append(note(platform, 'the platform run produced no complete report'))
    return notes


def combine(reports, root, read, source, check, notes=()):
    """Combine the present reports: `read(report, platform)` takes one report's measured facts,
    `source()` derives the pinned checkout's partition, `check(platform, facts, partition)` compares
    one platform's portion with it. Refuses only foreign reports; exits 1 only on failed tests."""
    commit = union_commit(reports, root)
    notes, measured, failed = list(notes), {}, []
    for platform, report in reports.items():
        if report is None:
            notes.append(note(platform, 'no platform report'))
            continue
        if tests_failed(report):
            failed.append(platform)
        notes.extend(report_notes(report, platform))
        try:
            measured[platform] = read(report, platform)
        except REPORT_DEFECTS as error:
            notes.append(note(platform, f'unusable platform measurement: {error}'))
    platforms, partition = {}, None
    if measured:
        try:
            partition = source()
        except SOURCE_DEFECTS as error:
            notes.append(note(None, f'candidate partition unavailable: {error}'))
            measured = {}
    for platform, facts in measured.items():
        try:
            platforms[platform] = check(platform, facts, partition)
        except REPORT_DEFECTS as error:
            notes.append(note(platform, f'partial platform portion: {error}'))
    return {'schema': 2, 'commit': commit, 'platforms': platforms, 'testsFailed': failed,
            'notes': notes, 'exitCode': 1 if failed else 0}


def run(verify, linux, windows, output):
    """Write the union to `output` and return its exit; foreign reports write nothing and exit 2."""
    reports, notes = load_reports(linux, windows)
    try:
        result = verify(reports['linux'], reports['windows'], notes)
    except ForeignReports as error:
        print(error, file=sys.stderr)
        return 2
    for item in result['notes']:
        print(f"note: {item['platform'] or 'union'}: {item['message']}")
    if result['testsFailed']:
        print(f"tests failed on: {', '.join(result['testsFailed'])}", file=sys.stderr)
    Path(output).write_text(json.dumps(result, indent=2) + '\n', encoding='utf-8')
    return result['exitCode']
