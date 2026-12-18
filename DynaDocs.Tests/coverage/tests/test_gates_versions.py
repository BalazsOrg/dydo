"""The `versions` collector of the `dotnet` static row: the provisioned toolchain, measured as pins.

Spec: dydo/reference/coverage-tools-statics.md (Static collectors: `versions`, and the paragraph on the
caller interpreter); dydo/reference/coverage-tools-provisioning.md (CPython 3.14.4 as `.python-version`
declares, the versions collector verifying the declaration and series and recording the observed patch
apart, the SDK pin 10.0.303). The caller's installed packages are a scratch `.dist-info` the driver puts on
its path, and `node` and `dotnet` are stand-ins printing a version. The JavaScript pins read the pnpm store
the held install would create (DYD-3390), so no row here provisions them and each names their gap."""
import json
import platform
import unittest

from gates_fixtures import Case

TOOLS = 'DynaDocs.Tests/coverage/'
LOCK = {'version': 2, 'dependencies': {'net10.0': {'Microsoft.CodeAnalysis': {
    'type': 'Direct', 'requested': '[4.14.0, )', 'resolved': '4.14.0', 'contentHash': 'hash-a'}}}}
ASSETS = {'libraries': {'Microsoft.CodeAnalysis/4.14.0': {'type': 'package', 'sha512': 'hash-a'},
                        'Local/1.0.0': {'type': 'project'}}}


class VersionsTests(Case):
    def collect(self, declared='3.14.4\n', lock='dydo-fixture-dist==1.2.3\n', installed='1.2.3',
                node='v26.13.0', sdk='10.0.303', assets=ASSETS):
        repository = self.repository()
        repository.write(TOOLS + '.python-version', declared)
        repository.write(TOOLS + 'requirements.lock', lock)
        repository.write(TOOLS + 'metrics/packages.lock.json', json.dumps(LOCK))
        repository.write(TOOLS + 'metrics/obj/project.assets.json', json.dumps(assets))
        site = repository.scratch.folder('site')
        (site / f'dydo_fixture_dist-{installed}.dist-info').mkdir()
        (site / f'dydo_fixture_dist-{installed}.dist-info/METADATA').write_text(
            f'Metadata-Version: 2.1\nName: dydo-fixture-dist\nVersion: {installed}\n', encoding='utf-8')
        repository.program('node', f'print({node!r})')
        repository.program('dotnet', f'print({sdk!r})')
        judged = repository.collect('dotnet', 'versions', sys_path=[site])
        return judged, {error['stack']: error for error in judged['versions']['errors']}

    def test_the_provisioned_toolchain_is_recorded_pin_by_pin(self):
        """Job: contract: coverage-tools-statics.md, versions records the resolved Python and .NET pins, node
        --version equal to v26.13.0 and dotnet --version equal to 10.0.303, and the declared Python runtime"""
        judged, errors = self.collect()

        facts = judged['versions']['facts']
        self.assertEqual(['javascript'], sorted(errors))
        # The observed patch is recorded apart; this host runs the declared 3.14.4, so the two cannot differ here.
        self.assertEqual(('3.14.4', platform.python_version()),
                         (facts['python']['declared_runtime'], facts['python']['runtime']))
        self.assertEqual([{'name': 'dydo-fixture-dist', 'version': '1.2.3'}], facts['python']['packages'])
        self.assertEqual({'microsoft.codeanalysis/4.14.0': 'hash-a'}, facts['dotnet']['packages'])
        self.assertEqual(('v26.13.0', '10.0.303'), (facts['node']['version'], facts['sdk']['version']))

    def test_a_caller_without_the_locked_packages_fails_the_row_closed(self):
        """Job: contract: coverage-tools-statics.md, running with an interpreter other than the assurance
        venv produces a gap such as No package metadata was found for <package> and fails the row with
        exit 2"""
        judged, errors = self.collect(lock='dydo-absent-package==1.0.0\n')

        self.assertEqual('No package metadata was found for dydo-absent-package', errors['python']['message'])
        self.assertEqual(2, judged.exit)

    def test_a_python_pin_that_is_not_the_declared_one_is_a_gap(self):
        """Job: contract: coverage-tools-provisioning.md, the runtime declaration is 3.14.4 and the packages are
        the lock's exact pins, so another declaration, an inexact lock line or another installed version is a gap"""
        for name, options, message in (
                ('declaration', {'declared': '3.14.3\n'}, 'Python runtime pin must contain exactly 3.14.4'),
                ('inexact lock', {'lock': 'dydo-fixture-dist>=1.2.3\n'}, 'Python lock must contain exact version pins'),
                ('installed', {'installed': '1.2.4'},
                 'Python resolved version mismatch: dydo-fixture-dist expected 1.2.3, found 1.2.4')):
            with self.subTest(name):
                judged, errors = self.collect(**options)

                self.assertEqual(message, errors['python']['message'])
                self.assertEqual(2, judged.exit)

    def test_a_node_or_sdk_other_than_the_pin_is_a_gap(self):
        """Job: contract: coverage-tools-statics.md, node --version must equal v26.13.0 and dotnet --version
        10.0.303"""
        judged, errors = self.collect(node='v26.12.0', sdk='11.0.101')

        self.assertEqual({'node': ('v26.13.0', 'v26.12.0'), 'sdk': ('10.0.303', '11.0.101')},
                         {stack: (errors[stack]['expected'], errors[stack]['actual']) for stack in ('node', 'sdk')})
        self.assertEqual(2, judged.exit)

    def test_a_restored_closure_that_differs_from_the_lock_is_a_gap(self):
        """Job: contract: coverage-tools-provisioning.md, the metrics closure is restored in locked mode, so a
        restored package whose hash differs from the lock is a gap"""
        assets = {'libraries': {'Microsoft.CodeAnalysis/4.14.0': {'type': 'package', 'sha512': 'hash-b'}}}

        judged, errors = self.collect(assets=assets)

        self.assertEqual('Resolved Roslyn/Sonar/Cecil dependency closure differs from the lock', errors['dotnet']['message'])
        self.assertEqual(2, judged.exit)


if __name__ == '__main__':
    unittest.main()
