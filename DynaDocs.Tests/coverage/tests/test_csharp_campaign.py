"""The C# coverage campaign's commands, flow and verdict, driven as run_tests.py drives it
(csharp_campaign_fixture.Campaign). Identity, template and restoration rows are in
test_csharp_campaign_identity.py.

Spec: dydo/reference/coverage-tools-measurement.md, "The C# campaign"; the `dotnet` row of
dydo/reference/coverage-tools-coverage.md. Two points come from the code and their tickets, not the
spec, which DYD-3404 corrects: the subject's suite filters out the Release proofs (DYD-840,
release-proofs.json `coverageFilter`), and the runner passes the subject its `--verdict` (DYD-2495)."""
import os
import sys
import tempfile
import unittest
from pathlib import Path

from csharp_campaign_fixture import ALIASES, COVERAGE_FILTER, POSIX_ONLY, Campaign


@POSIX_ONLY
class CampaignCommandTests(unittest.TestCase):

    def test_the_campaign_builds_instruments_and_runs_exactly_the_specified_commands(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", the three builds, the exact
        prepare and runner commands and the subject's suite (DYD-840 filter, DYD-2495 verdict)"""
        campaign = Campaign(self)
        self.assertEqual(0, campaign.run(), campaign.result.stderr)
        root, results = campaign.root, campaign.results
        self.assertEqual(sorted([['build', 'DynaDocs.sln', '-c', 'Debug'],
                                 ['build', 'DynaDocs.Tests/coverage/metrics/GateMetrics.csproj', '-c', 'Debug'],
                                 ['build', 'DynaDocs.Tests/coverage/metrics/GateMetrics.csproj', '-c', 'Release']]),
                         sorted(row[:4] for row in campaign.calls('build')))
        self.assertEqual([['tool', 'run', 'altcover', '--',
                           f'--inputDirectory={root}/bin/Debug/net10.0',
                           f'--inputDirectory={root}/DynaDocs.Tests/bin/Debug/net10.0',
                           f'--inputDirectory={root}/DynaDocs.Tests/coverage/metrics/bin/Debug/net10.0',
                           '--inplace', f'--report={results}/template.opencover.xml', '--reportFormat=OpenCover',
                           '--eager', '--localSource', '--visibleBranches',
                           '--assemblyFilter=^(?!(dydo|DynaDocs.Tests|GateMetrics)$).*']], campaign.calls('prepare'))
        self.assertEqual([['tool', 'run', 'altcover', '--', 'runner',
                           f'--recorderDirectory={root}/DynaDocs.Tests/bin/Debug/net10.0',
                           f'--workingDirectory={root}', f'--executable={sys.executable}',
                           f'--outputFile={results}/coverage.opencover.xml', '--summary=N', '--',
                           f'{root}/DynaDocs.Tests/coverage/csharp_coverage.py', '--_subject', '--root', str(root),
                           '--verdict', f'{results}/subject.json']], campaign.calls('runner'))
        [suite] = campaign.calls('test')
        self.assertEqual(['test', 'DynaDocs.sln', '-c', 'Debug', '--no-build'], suite[:5])
        self.assertIn('--filter', suite)
        self.assertEqual(COVERAGE_FILTER, suite[suite.index('--filter') + 1])
        self.assertEqual(['--', 'RunConfiguration.TreatNoTestsAsError=true'], suite[-2:])

    def test_a_maintained_method_is_measured_under_its_original_owner(self):
        """Job: contract: coverage-tools-measurement "The C# campaign" and "Portable-PDB document
        origins", only maintained points create a denominator: a maintained method's unvisited point
        is 0 of 1 under its source owner, also when instrumentation renumbers its token"""
        for change in (None, 'renumber'):
            with self.subTest(change=change):
                campaign = Campaign(self, maintained=True, prepare_change=change)
                self.assertEqual(0, campaign.run(), campaign.result.stderr)
                modules = campaign.joined_modules()
                self.assertEqual(['src/A.cs'], sorted(modules))
                self.assertEqual({'1': 0}, modules['src/A.cs']['lines'])
                [method] = modules['src/A.cs']['methods']
                self.assertEqual((0, 1), (method['covered'], method['total']))
                self.assertIn('A.G()', method['id'])
                self.assertIn('System.Void dydo.A::G()', method['id'])

    def test_a_visited_maintained_point_is_covered(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", the collected report's visits
        reach the join: a visited maintained point is 1 of 1"""
        campaign = Campaign(self, maintained=True, hits=3)
        self.assertEqual(0, campaign.run(), campaign.result.stderr)
        [method] = campaign.joined_modules()['src/A.cs']['methods']
        self.assertEqual((1, 1), (method['covered'], method['total']))

    def test_the_instrumented_outputs_are_restored_in_place_byte_for_byte(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", `--inplace` instruments the
        built outputs where they are, and the originals are restored after the run, byte for byte,
        also when the run changed an instrumented PDB"""
        for change in (None, 'pdb'):
            with self.subTest(change=change):
                campaign = Campaign(self, runner_change=change)
                self.assertEqual(0, campaign.run(), campaign.result.stderr)
                originals = campaign.originals()
                self.assertTrue({alias for alias in ALIASES} <= set(originals))
                for path, text in originals.items():
                    self.assertEqual(text, (campaign.root / path).read_text(encoding='utf-8'), path)

    def test_a_failed_build_is_no_report_and_instruments_nothing(self):
        """Job: contract: coverage-tools-coverage `dotnet` row, a campaign that cannot build produces
        no report, exit 2, and never reaches AltCover"""
        for build in ('sln', 'metrics', 'producer'):
            with self.subTest(build):
                campaign = Campaign(self, build_fail=[build])
                self.assertEqual(2, campaign.run())
                self.assertEqual([], campaign.calls('prepare') + campaign.calls('runner'))

    def test_selected_test_arguments_are_refused_before_anything_runs(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", supplying selected-test
        arguments to a coverage row is exit 2"""
        campaign = Campaign(self)
        self.assertEqual(2, campaign.run(extra=['--filter', 'FullyQualifiedName~One']))
        self.assertEqual([], campaign.calls())

    def test_the_denominator_instruments_and_joins_without_running_the_suite(self):
        """Job: contract: testing-measurements ".NET platform coverage", the union rebuilds the commit's
        complete zero-hit denominator: built, instrumented and joined, no suite"""
        campaign = Campaign(self, maintained=True)
        self.assertEqual(0, campaign.run(denominator=True), campaign.result.stderr)
        self.assertEqual([], campaign.calls('runner') + campaign.calls('test'))
        self.assertEqual({'1': 0}, campaign.joined_modules()['src/A.cs']['lines'])
        self.assertFalse(campaign.dll(ALIASES[0])['instrumented'])


@POSIX_ONLY
class CampaignVerdictTests(unittest.TestCase):
    """The suite's own record decides failed tests; the runner's exit also covers AltCover's collection."""

    def test_the_campaign_exit_follows_the_suite_record(self):
        """Job: contract: coverage-tools-coverage `dotnet` row; trap: DYD-2495, DYD-2498, a recorded
        failure is 1, whatever the runner exited; a failed collection after a recorded pass, no record,
        or no collected report is 2; a failure the suite could not record is 3; none is joined"""
        cases = {'failed tests, runner failed': ({'test_exit': 1}, 1),
                 'failed tests, runner passed': ({'test_exit': 1, 'runner_exit': 0}, 1),
                 'collection failed after passing tests': ({'runner_exit': 1}, 2),
                 'runner failed, no suite record': ({'skip_subject': True, 'runner_exit': 1}, 2),
                 'failed tests, record unwritable': ({'test_exit': 1, 'verdict_unwritable': True}, 3),
                 'passing tests, record unwritable': ({'verdict_unwritable': True}, 2),
                 'passing tests, no collected report': ({'collected': False}, 2)}
        for name, (plan, expected) in cases.items():
            with self.subTest(name):
                campaign = Campaign(self, **plan)
                self.assertEqual(expected, campaign.run(), campaign.result.stderr)
                self.assertFalse((campaign.results / 'joined.json').exists())

    def test_the_suite_records_its_own_exit(self):
        """Job: contract: coverage-tools-coverage `dotnet` row, the suite under the runner records its
        own exit in subject.json, whatever the runner's exit"""
        for status in (0, 1):
            with self.subTest(status=status):
                campaign = Campaign(self, test_exit=status, runner_exit=0)
                campaign.run()
                self.assertEqual({'exit': status}, campaign.evidence('subject.json'))


@POSIX_ONLY
class CampaignFixtureTests(unittest.TestCase):
    """The fixture's launcher: the trap of DYD-3423's launcher finding and of DYD-3424."""

    def test_paths_holding_quotes_and_shell_syntax_stay_data(self):
        """Job: trap: DYD-3423 blocker 2, a temp path holding a quote and a command substitution reaches
        the fake dotnet as data: the campaign measures, and the substitution never runs"""
        with tempfile.TemporaryDirectory() as folder:
            parent = Path(folder).resolve() / "O'Brien $(touch INJECTED)"
            parent.mkdir()
            campaign = Campaign(self, temp_parent=parent)
            self.assertEqual(0, campaign.run(), campaign.result.stderr)
            self.assertTrue((campaign.results / 'joined.json').is_file())
            self.assertEqual([], [str(path) for path in Path(folder).rglob('INJECTED')])

    def test_dotnet_is_found_in_the_scratch_folder_or_nowhere(self):
        """Job: trap: DYD-3424, the campaign's PATH is the scratch folder alone, so a stub that cannot
        run is no report, exit 2, and no other dotnet is reached"""
        campaign = Campaign(self)
        self.assertEqual([str(campaign.stub.parent)], campaign.env['PATH'].split(os.pathsep))
        campaign.stub.chmod(0o644)
        self.assertEqual(2, campaign.run())
        self.assertEqual([], campaign.calls())

    def test_setup_refuses_a_stub_that_cannot_run(self):
        """Job: trap: DYD-3424, a stub that cannot execute, as on a noexec temp mount, fails at setup
        naming the stub, before any campaign"""
        campaign = Campaign(self, stub_mode=0o644)
        with self.assertRaises(RuntimeError) as raised:
            campaign.probe()
        self.assertIn(str(campaign.stub), str(raised.exception))
        self.assertEqual([], campaign.calls())


if __name__ == '__main__':
    unittest.main()
