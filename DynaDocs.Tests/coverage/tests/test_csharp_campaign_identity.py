"""The C# campaign's identity proof: before instrumentation, after it and after restoration, and the
template's binding to the original MethodDef tokens. Driven as run_tests.py drives the campaign
(csharp_campaign_fixture.Campaign).

Spec: dydo/reference/coverage-tools-measurement.md, "The C# campaign" and "OpenCover and MethodDef
token schema". Each changed identity is its own method, so a red check can name the input it broke."""
import unittest

import csharp_campaign_fake as fake
from csharp_campaign_fixture import POSIX_ONLY, Campaign


@POSIX_ONLY
class InstrumentedIdentityTests(unittest.TestCase):
    """After instrumentation the MVID, the PDB, its document table, every point and the maintained
    sources must be unchanged, or the campaign is exit 2 before the suite runs."""

    def refused_before_the_suite(self, **plan):
        campaign = Campaign(self, **plan)
        self.assertEqual(2, campaign.run())
        self.assertEqual([], campaign.calls('runner'))
        self.assertTrue((campaign.results / 'identity-pre.json').is_file())
        return campaign

    def test_a_changed_mvid_is_refused(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", an MVID changed by
        instrumentation is exit 2 before the suite runs"""
        self.refused_before_the_suite(prepare_change='mvid')

    def test_changed_pdb_bytes_are_refused(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", PDB bytes changed by
        instrumentation are exit 2 before the suite runs"""
        self.refused_before_the_suite(prepare_change='pdb')

    def test_a_changed_document_table_is_refused(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", a document table changed by
        instrumentation is exit 2 before the suite runs"""
        self.refused_before_the_suite(prepare_change='documents')

    def test_a_changed_point_is_refused(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", a point changed by
        instrumentation is exit 2 before the suite runs"""
        self.refused_before_the_suite(prepare_change='point')

    def test_changed_maintained_source_bytes_are_refused(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", maintained source bytes changed
        during instrumentation are exit 2 before the suite runs"""
        self.refused_before_the_suite(prepare_change='source', maintained=True)

    def test_two_copies_of_one_assembly_with_different_identities_are_refused_before_instrumenting(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", identity is captured before
        instrumentation: two built copies of one assembly that differ are exit 2 before AltCover runs"""
        campaign = Campaign(self, conflicting_alias=True)
        self.assertEqual(2, campaign.run())
        self.assertEqual([], campaign.calls('prepare'))

    def test_a_report_module_may_name_the_original_or_its_saved_sibling_and_nothing_else(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", the report may name either the
        original path or AltCover's `__Saved` sibling; any other module path is no report"""
        for module_path, expected in (('canonical', 0), ('saved', 0), ('foreign', 2)):
            with self.subTest(module_path):
                campaign = Campaign(self, module_path=module_path)
                self.assertEqual(expected, campaign.run(), campaign.result.stderr)
                self.assertEqual(expected == 0, bool(campaign.calls('runner')))


@POSIX_ONLY
class TemplateMapTests(unittest.TestCase):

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


@POSIX_ONLY
class RestoredIdentityTests(unittest.TestCase):
    """After restoration identity is compared again: the bytes of every output and maintained source,
    and every identity field the producer reports."""

    def test_a_restored_campaign_reports_the_identity_it_started_with(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", after restoration each assembly's
        hash, PDB hash, MVID, document table, tokens, signatures and points equal the originals'"""
        campaign = Campaign(self, maintained=True)
        self.assertEqual(0, campaign.run(), campaign.result.stderr)
        fields = ('sha256', 'pdb_sha256', 'module_id', 'documents', 'methods')

        def identity(name):
            return {tuple(row['aliases']): {field: row['facts'][field] for field in fields}
                    for row in campaign.evidence(name)}
        self.assertEqual(identity('identity-pre.json'), identity('identity-post.json'))
        self.assertEqual(3, len(identity('identity-post.json')))
        # The fixture's maintained method, by its known token, signature and point, in both identities.
        point = {'path': fake.MAINTAINED, 'origin': 'maintained', **fake.POINT}
        for name in ('identity-pre.json', 'identity-post.json'):
            with self.subTest(name):
                [dydo] = [row['facts'] for row in campaign.evidence(name) if row['facts']['assembly_name'] == 'dydo']
                [method] = [row for row in dydo['methods'] if row['token'] == fake.TOKEN + 1]
                self.assertEqual('System.Void dydo.A::G()', method['identity'])
                self.assertEqual([point], [{key: value[key] for key in point} for value in method['points']])

    def assert_refused_after_the_run(self, **plan):
        campaign = Campaign(self, **plan)
        self.assertEqual(2, campaign.run())
        self.assertTrue(campaign.calls('runner'))
        self.assertFalse((campaign.results / 'identity-post.json').exists())
        self.assertFalse((campaign.results / 'joined.json').exists())

    def test_restored_bytes_that_differ_are_refused(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", a maintained source or staged
        original changed during the run is exit 2 with no join"""
        for plan in ({'runner_change': 'source', 'maintained': True}, {'runner_change': 'staged_dll'}):
            with self.subTest(plan):
                self.assert_refused_after_the_run(**plan)

    def test_a_restored_identity_that_differs_is_refused(self):
        """Job: contract: coverage-tools-measurement "The C# campaign", an MVID, token, signature,
        document table or point the producer reports differently after restoration, over unchanged
        bytes, is exit 2 with no join"""
        for field in ('mvid', 'token', 'signature', 'documents', 'points'):
            with self.subTest(field):
                self.assert_refused_after_the_run(post_drift=field)


if __name__ == '__main__':
    unittest.main()
