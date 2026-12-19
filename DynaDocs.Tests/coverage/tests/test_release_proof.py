"""`release_proof.py verify`, the judge of the dormant Release performance-proof lane, at its command line.

Spec: dydo/guides/testing-measurements.md (the dormant suite: judge the TRX against the map, all 120 mapped
results present once and passed, from the Release build, the lane check included; its receipt). Each case
writes a TRX built from the live release-proofs.json into its scratch folder and runs `verify` with an
environment built from nothing. `run` builds and runs the real suite, so no row starts it."""
import json
import os
from pathlib import Path
import subprocess
import sys
import unittest

from platform_fixtures import TOOLS, Scratch

MAP = json.loads((TOOLS / 'release-proofs.json').read_text(encoding='utf-8'))
RELEASE = '/runner/work/dydo/DynaDocs.Tests/bin/Release/net10.0/dynadocs.tests.dll'


def lane():
    """[(method, case)] of one complete lane run: every proof's cases and the lane check once."""
    runs = [(row['proof'], case) for row in MAP['proofs'] for case in range(row['cases'])]
    return runs + [(MAP['laneCheck'], 0)]


def trx(runs, outcome=lambda index: 'Passed', storage=lambda index: RELEASE, results=None):
    definitions, rows = [], []
    for index, (method, case) in enumerate(runs):
        owner, name = method.rsplit('.', 1)
        definitions.append(f'<UnitTest id="t{index}" storage="{storage(index)}">'
                           f'<TestMethod className="{owner}" name="{name}(case: {case})" /></UnitTest>')
        rows.append(f'<UnitTestResult testId="t{index}" outcome="{outcome(index)}" />')
    rows = rows if results is None else results(rows)
    return ('<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">'
            f'<TestDefinitions>{"".join(definitions)}</TestDefinitions><Results>{"".join(rows)}</Results>'
            f'<ResultSummary><Counters total="{len(rows)}" passed="{len(rows)}" /></ResultSummary></TestRun>')


@unittest.skipUnless(os.name == 'posix', 'no shell stand-in here, but the child gets a POSIX environment built '
                                         'from nothing; Windows is not tested (16 Dec ruling)')
class ReleaseProofVerifyTests(unittest.TestCase):
    def verify(self, text):
        scratch = Scratch(self)
        evidence, receipt = scratch.path / 'release-proof.trx', scratch.path / 'out/receipt.json'
        if text is not None:
            evidence.write_text(text, encoding='utf-8')
        child = subprocess.run([sys.executable, '-E', '-s', str(TOOLS / 'release_proof.py'), 'verify', '--trx',
                                str(evidence), '--receipt', str(receipt)], env=scratch.environment(),
                               cwd=scratch.path, capture_output=True, text=True, timeout=120)
        return child, json.loads(Path(receipt).read_text(encoding='utf-8'))

    def test_the_map_names_120_results_the_lane_check_included(self):
        """Job: contract: testing-measurements.md, all 120 mapped results, the lane check included"""
        self.assertEqual(120, len(lane()))

    def test_a_complete_passing_release_lane_passes_with_its_receipt(self):
        """Job: contract: testing-measurements.md, every mapped result present once and passed, from the Release
        build, passes the suite and writes its receipt"""
        child, receipt = self.verify(trx(lane()))

        self.assertEqual(0, child.returncode, child.stderr)
        self.assertEqual(('pass', []), (receipt['verdict'], receipt['problems']))
        self.assertEqual(120, sum(receipt['counts'].values()))

    def test_evidence_that_is_not_a_complete_passing_release_lane_fails(self):
        """Job: contract: testing-measurements.md, a missing, failed, repeated, unmapped or non-Release result,
        a missing lane check, or no TRX at all, fails the suite with its receipt saying why"""
        runs = lane()
        cases = {
            'a case missing': trx(runs[1:]),
            'a case failed': trx(runs, outcome=lambda index: 'Failed' if index == 5 else 'Passed'),
            'a result repeated': trx(runs, results=lambda rows: rows + rows[:1]),
            # Same counts and totals: only the per-test identity check sees that case 1 never reported.
            'a result repeated in place of another case': trx(runs, results=lambda rows: [rows[0], rows[0], *rows[2:]]),
            'an unmapped test': trx(runs + [('DynaDocs.Tests.Services.Other.Unmapped', 0)]),
            'a Debug build': trx(runs, storage=lambda index: RELEASE.replace('/Release/', '/Debug/') if index == 7 else RELEASE),
            'no lane check': trx(runs[:-1]),
            'no TRX': None}
        for name, text in cases.items():
            with self.subTest(name):
                child, receipt = self.verify(text)

                self.assertEqual(1, child.returncode)
                self.assertEqual('fail', receipt['verdict'])
                self.assertTrue(receipt['problems'])


if __name__ == '__main__':
    unittest.main()
