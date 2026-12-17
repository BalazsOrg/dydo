"""The C# coverage campaign, driven as run_tests.py drives it: `csharp_coverage.py --root --result-root
--extra-json` in a checkout copy, with a fake `dotnet` (csharp_campaign_fake.py) first on a scratch PATH.

Spec: dydo/reference/coverage-tools-measurement.md, "The C# campaign"; the `dotnet` row of
dydo/reference/coverage-tools-coverage.md. Two points come from the code and their tickets, not the
spec, which DYD-3404 corrects: the subject's suite filters out the Release proofs (DYD-840,
release-proofs.json `coverageFilter`), and the runner passes the subject its `--verdict` (DYD-2495)."""
import json
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

TOOLS = Path(__file__).resolve().parents[1]
FAKE = Path(__file__).with_name('csharp_campaign_fake.py')
COVERAGE_FILTER = 'FullyQualifiedName!~Fixture.ReleaseProof'
PROOF_MAP = {'schema': 1, 'decision': 'fixture', 'trait': 'fixture', 'releaseFilter': 'FullyQualifiedName~Fixture',
             'coverageFilter': COVERAGE_FILTER, 'assembly': 'fixture', 'laneCheck': 'Fixture.Lane.Check',
             'proofs': [{'proof': 'Fixture.ReleaseProof.P', 'lane': 'Release', 'cases': 1,
                         'assertions': ['a'], 'witness': 'Fixture.Witness.W'}]}
ALIASES = ('bin/Debug/net10.0/dydo.dll', 'DynaDocs.Tests/bin/Debug/net10.0/dydo.dll',
           'DynaDocs.Tests/bin/Debug/net10.0/DynaDocs.Tests.dll',
           'DynaDocs.Tests/coverage/metrics/bin/Debug/net10.0/GateMetrics.dll')


class Campaign:
    """One campaign in a scratch checkout copy, its environment built from nothing: no HOME, XDG,
    BASH_ENV, proxy, git or dotnet variable of the runner's reaches it."""

    def __init__(self, test, **plan):
        folder = tempfile.TemporaryDirectory()
        test.addCleanup(folder.cleanup)
        base = Path(folder.name).resolve()
        if ':' in str(base) or "'" in str(base) or "'" in sys.executable:
            raise RuntimeError(f'the temp folder {base} cannot sit on PATH or in a shell quote; use another TMPDIR')
        self.root, self.base = base / 'repo', base
        tools = self.root / 'DynaDocs.Tests/coverage'
        tools.mkdir(parents=True)
        for source in TOOLS.glob('*.py'):
            shutil.copy2(source, tools / source.name)
        (tools / 'release-proofs.json').write_text(json.dumps(PROOF_MAP), encoding='utf-8')
        if plan.get('maintained'):
            (self.root / 'src').mkdir()
            (self.root / 'src/A.cs').write_text('class A { void G() { } }\n', encoding='utf-8')
        fake, scratch = base / 'fake', base / 'bin'
        for path in (fake, scratch, base / 'home', base / 'tmp'):
            path.mkdir()
        dotnet = scratch / 'dotnet'
        dotnet.write_text(f"#!/bin/sh\nexec '{sys.executable}' -I '{FAKE}' \"$@\"\n", encoding='utf-8')
        dotnet.chmod(0o755)
        (fake / 'scenario.json').write_text(json.dumps(plan), encoding='utf-8')
        self.calls_file = fake / 'calls.jsonl'
        self.results = self.root / 'dydo/_system/.local/csharp-campaign-results'
        self.env = {'PATH': os.pathsep.join([str(scratch), '/usr/bin', '/bin']), 'HOME': str(base / 'home'),
                    'TMPDIR': str(base / 'tmp'), 'LANG': 'C.UTF-8', 'PYTHONDONTWRITEBYTECODE': '1',
                    'FAKE_DOTNET_SCENARIO': str(fake / 'scenario.json')}

    def run(self, extra=(), denominator=False):
        argv = [sys.executable, str(self.root / 'DynaDocs.Tests/coverage/csharp_coverage.py'), '--root', str(self.root),
                '--result-root', str(self.results), '--extra-json', json.dumps(list(extra))]
        self.result = subprocess.run([*argv, *(['--denominator'] if denominator else [])], cwd=self.root,
                                     env=self.env, capture_output=True, text=True, timeout=300)
        return self.result.returncode

    def calls(self, kind=None):
        if not self.calls_file.is_file():
            return []
        rows = [json.loads(line)['argv'] for line in self.calls_file.read_text(encoding='utf-8').splitlines()]
        kinds = {'build': lambda a: a[:1] == ['build'], 'test': lambda a: a[:1] == ['test'],
                 'prepare': lambda a: a[:4] == ['tool', 'run', 'altcover', '--'] and a[4:5] != ['runner'],
                 'runner': lambda a: a[:5] == ['tool', 'run', 'altcover', '--', 'runner']}
        return rows if kind is None else [row for row in rows if kinds[kind](row)]

    def dll(self, alias):
        return json.loads((self.root / alias).read_text(encoding='utf-8'))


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
        self.assertEqual(COVERAGE_FILTER, suite[suite.index('--filter') + 1])
        self.assertEqual(['--', 'RunConfiguration.TreatNoTestsAsError=true'], suite[-2:])
        self.assertTrue((results / 'joined.json').is_file())

    def test_the_instrumented_outputs_are_restored_in_place(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", `--inplace` instruments the
        built outputs where they are and the campaign restores the staged originals after the run"""
        campaign = Campaign(self)
        self.assertEqual(0, campaign.run(), campaign.result.stderr)
        for alias in ALIASES:
            with self.subTest(alias):
                self.assertFalse(campaign.dll(alias)['instrumented'])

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
        campaign = Campaign(self)
        self.assertEqual(0, campaign.run(denominator=True), campaign.result.stderr)
        self.assertEqual([], campaign.calls('runner') + campaign.calls('test'))
        self.assertTrue((campaign.results / 'joined.json').is_file())
        self.assertFalse(campaign.dll(ALIASES[0])['instrumented'])


class CampaignIdentityTests(unittest.TestCase):
    """Identity is proved before instrumentation, after it and after restoration (coverage-tools-measurement)."""

    def test_a_report_module_may_name_the_original_or_its_saved_sibling_and_nothing_else(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", the report may name either the
        original path or AltCover's `__Saved` sibling; any other module path is no report"""
        for module_path, expected in (('canonical', 0), ('saved', 0), ('foreign', 2)):
            with self.subTest(module_path):
                campaign = Campaign(self, module_path=module_path)
                self.assertEqual(expected, campaign.run(), campaign.result.stderr)
                self.assertEqual(expected == 0, bool(campaign.calls('runner')))

    def test_instrumentation_that_changes_an_identity_is_no_report(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", the MVID, PDB, document table,
        points and maintained source bytes are compared after instrumentation; a change is exit 2
        before the suite runs"""
        for change in ('mvid', 'pdb', 'documents', 'point', 'source'):
            with self.subTest(change):
                campaign = Campaign(self, prepare_change=change, maintained=change == 'source')
                self.assertEqual(2, campaign.run())
                self.assertEqual([], campaign.calls('runner'))
                self.assertTrue((campaign.results / 'identity-pre.json').is_file())

    def test_instrumented_renumbering_of_method_tokens_still_measures(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", the template is mapped to the
        original MethodDef tokens, so instrumented renumbering never rebinds or refuses a method"""
        campaign = Campaign(self, prepare_change='renumber')
        self.assertEqual(0, campaign.run(), campaign.result.stderr)
        self.assertTrue((campaign.results / 'joined.json').is_file())

    def test_a_template_that_does_not_map_to_the_original_tokens_is_no_report(self):
        """Job: contract: coverage-tools-measurement "The C# campaign" and its MethodDef token schema,
        a template token, signature, module or hash that does not bind one original is exit 2
        before the suite runs"""
        for edit in ('unknown_token', 'wrong_name', 'duplicate_token', 'non_decimal', 'bad_hash',
                     'missing_module', 'ambiguous_module', 'extra_module'):
            with self.subTest(edit):
                campaign = Campaign(self, template_edits=[edit])
                self.assertEqual(2, campaign.run())
                self.assertEqual([], campaign.calls('runner'))

    def test_a_prepare_without_its_template_is_no_report(self):
        """Job: contract: coverage-tools-coverage `dotnet` row, a failed AltCover prepare, or one that
        wrote no template, is exit 2 before the suite runs"""
        for plan in ({'prepare_exit': 1}, {'no_template': True}):
            with self.subTest(plan):
                campaign = Campaign(self, **plan)
                self.assertEqual(2, campaign.run())
                self.assertEqual([], campaign.calls('runner'))

    def test_a_collected_report_that_changes_the_template_map_is_no_report(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", the collected report must
        produce the template's map; a dropped or renamed method, or no report, is exit 2"""
        for plan in ({'collected_edits': ['drop_method']}, {'collected_edits': ['wrong_name']}, {'collected': False}):
            with self.subTest(plan):
                campaign = Campaign(self, **plan)
                self.assertEqual(2, campaign.run())
                self.assertTrue(campaign.calls('runner'))
                self.assertFalse((campaign.results / 'joined.json').exists())

    def test_a_restoration_that_does_not_reproduce_the_originals_is_no_report(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", identity is compared again after
        restoration: a changed source, staged assembly or reported identity is exit 2 with no join"""
        for change in ('source', 'staged_dll', 'producer_mvid'):
            with self.subTest(change):
                campaign = Campaign(self, runner_change=change, maintained=change == 'source')
                self.assertEqual(2, campaign.run())
                self.assertTrue(campaign.calls('runner'))
                self.assertFalse((campaign.results / 'identity-post.json').exists())
                self.assertFalse((campaign.results / 'joined.json').exists())


class CampaignVerdictTests(unittest.TestCase):
    """The suite's own record decides failed tests; the runner's exit also covers AltCover's collection."""

    def test_the_campaign_exit_follows_the_suite_record(self):
        """Job: contract: coverage-tools-coverage `dotnet` row; trap: DYD-2495, DYD-2498, a recorded
        failure is 1; a failed collection after a recorded pass, no record, or no collected report is 2;
        a failure the suite could not record is 3"""
        cases = {'failed tests': ({'test_exit': 1}, 1),
                 'collection failed after passing tests': ({'runner_exit': 1}, 2),
                 'runner failed, no suite record': ({'skip_subject': True, 'runner_exit': 1}, 2),
                 'failed tests, record unwritable': ({'test_exit': 1, 'verdict_unwritable': True}, 3),
                 'passing tests, record unwritable': ({'verdict_unwritable': True}, 2),
                 'passing tests, no collected report': ({'collected': False}, 2)}
        for name, (plan, expected) in cases.items():
            with self.subTest(name):
                campaign = Campaign(self, **plan)
                self.assertEqual(expected, campaign.run(), campaign.result.stderr)
                self.assertEqual(expected == 0, (campaign.results / 'joined.json').is_file())

    def test_the_suite_records_its_own_exit(self):
        """Job: contract: coverage-tools-coverage `dotnet` row, the suite under the runner records its
        own exit in subject.json, whatever the runner's exit"""
        for status in (0, 1):
            with self.subTest(status=status):
                campaign = Campaign(self, test_exit=status, runner_exit=0)
                campaign.run()
                record = json.loads((campaign.results / 'subject.json').read_text(encoding='utf-8'))
                self.assertEqual({'exit': status}, record)


if __name__ == '__main__':
    unittest.main()
