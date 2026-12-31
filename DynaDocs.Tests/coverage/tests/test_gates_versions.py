"""The `versions` collector of the `dotnet` static row: the provisioned toolchain, measured as pins.

Spec: dydo/reference/coverage-tools-statics.md (Static collectors: `versions`, and the paragraph on the
caller interpreter); dydo/reference/coverage-tools-measurement.md (Toolchain provenance: what fails the
row closed, and what Python evidence records); dydo/reference/coverage-tools-provisioning.md (CPython 3.14.4,
SDK 10.0.303). The caller's installed packages are a scratch `.dist-info` the driver puts on its path, and
`node` and `dotnet` are stand-ins printing a version. The JavaScript toolchain is a declared-nothing manifest,
its lock and an empty pnpm store, so a clean fixture passes and each row breaks one pin; the real pnpm
install stays held (DYD-3390)."""
import hashlib
import json
import platform
import unittest

from gates_fixtures import SHELL_STAND_INS, Case

TOOLS = 'DynaDocs.Tests/coverage/'
DECLARED = '3.14.4\n'
LOCK_TEXT = 'dydo-fixture-dist==1.2.3\n'
PNPM_LOCK = ("lockfileVersion: '9.0'\n\nimporters:\n\n  .:\n    dependencies: {}\n\n"
             "packages: {}\n\nsnapshots: {}\n")
NUGET_LOCK = {'version': 2, 'dependencies': {'net10.0': {'Microsoft.CodeAnalysis': {
    'type': 'Direct', 'requested': '[4.14.0, )', 'resolved': '4.14.0', 'contentHash': 'hash-a'}}}}
ASSETS = {'libraries': {'Microsoft.CodeAnalysis/4.14.0': {'type': 'package', 'sha512': 'hash-a'},
                        'Local/1.0.0': {'type': 'project'}}}


def sha256(text):
    return hashlib.sha256(text.encode('utf-8')).hexdigest()


class VersionsTests(Case):
    def collect(self, declared=DECLARED, lock=LOCK_TEXT, installed='1.2.3', node='v26.13.0', sdk='10.0.303',
                assets=ASSETS, javascript=None):
        repository = self.repository()
        repository.write(TOOLS + '.python-version', declared)
        repository.write(TOOLS + 'requirements.lock', lock)
        repository.write(TOOLS + 'package.json', json.dumps({'dependencies': javascript or {}}))
        repository.write(TOOLS + 'pnpm-lock.yaml', PNPM_LOCK)
        (repository.root / TOOLS / 'node_modules/.pnpm').mkdir(parents=True)
        for name, version in (javascript or {}).items():
            # Installed as declared, so only the lock's disagreement can fail the row.
            repository.write(f'{TOOLS}node_modules/{name}/package.json', json.dumps({'name': name, 'version': version}))
        repository.write(TOOLS + 'metrics/packages.lock.json', json.dumps(NUGET_LOCK))
        repository.write(TOOLS + 'metrics/obj/project.assets.json', json.dumps(assets))
        site = repository.scratch.folder('site')
        (site / f'dydo_fixture_dist-{installed}.dist-info').mkdir()
        (site / f'dydo_fixture_dist-{installed}.dist-info/METADATA').write_text(
            f'Metadata-Version: 2.1\nName: dydo-fixture-dist\nVersion: {installed}\n', encoding='utf-8')
        repository.program('node', f'print({node!r})')
        repository.program('dotnet', f'print({sdk!r})')
        judged = repository.collect('dotnet', 'versions', sys_path=[site])
        return judged, {error['stack']: error for error in judged['versions']['errors']}

    def test_a_toolchain_matching_every_pin_passes_and_records_its_python_evidence(self):
        """Job: contract: coverage-tools-measurement.md, a provisioned toolchain matching every declaration passes
        the row, and Python evidence records the declared pin and its hash, the observed implementation and
        patch, and the requirements-lock hash"""
        judged, errors = self.collect()

        python = judged['versions']['facts']['python']
        self.assertEqual(({}, 0), (errors, judged.exit))
        self.assertEqual({'declared_runtime': '3.14.4', 'runtime_pin_sha256': sha256(DECLARED),
                          'implementation': 'CPython', 'runtime': platform.python_version(),
                          'lock_sha256': sha256(LOCK_TEXT),
                          'packages': [{'name': 'dydo-fixture-dist', 'version': '1.2.3'}]},
                         {key: python[key] for key in ('declared_runtime', 'runtime_pin_sha256', 'implementation',
                                                       'runtime', 'lock_sha256', 'packages')})

    def test_the_resolved_dotnet_closure_and_native_runtimes_are_recorded(self):
        """Job: contract: coverage-tools-statics.md, versions records the resolved .NET pins, node --version
        and dotnet --version"""
        judged, _errors = self.collect()

        facts = judged['versions']['facts']
        self.assertEqual({'microsoft.codeanalysis/4.14.0': 'hash-a'}, facts['dotnet']['packages'])
        self.assertEqual(('v26.13.0', '10.0.303'), (facts['node']['version'], facts['sdk']['version']))

    def test_a_caller_without_the_locked_packages_fails_the_row_closed(self):
        """Job: contract: coverage-tools-statics.md, running with an interpreter other than the assurance
        venv produces a gap such as No package metadata was found for <package> and fails the row with
        exit 2"""
        judged, errors = self.collect(lock='dydo-absent-package==1.0.0\n')

        self.assertEqual(['python'], list(errors))
        self.assertIn('dydo-absent-package', errors['python']['message'])
        self.assertEqual(2, judged.exit)

    def test_each_python_pin_that_is_not_the_declared_one_fails_the_row(self):
        """Job: contract: coverage-tools-measurement.md, the row fails closed if the Python declaration is not
        exactly 3.14.4, or if an installed version differs from its exact lock pin"""
        for name, options, evidence in (('declaration', {'declared': '3.14.3\n'}, '3.14.4'),
                                        ('inexact lock', {'lock': 'dydo-fixture-dist>=1.2.3\n'}, ''),
                                        ('installed', {'installed': '1.2.4'}, '1.2.4')):
            with self.subTest(name):
                judged, errors = self.collect(**options)

                self.assertEqual(['python'], list(errors))
                self.assertIn(evidence, errors['python']['message'])
                self.assertEqual(2, judged.exit)

    def test_a_declared_javascript_dependency_the_lock_does_not_pin_fails_the_row(self):
        """Job: contract: coverage-tools-measurement.md, the row fails closed if a declared JavaScript
        dependency and the lock disagree"""
        judged, errors = self.collect(javascript={'eslint': '9.0.0'})

        self.assertEqual(['javascript'], list(errors))
        self.assertIn('eslint', errors['javascript']['message'])
        self.assertEqual(2, judged.exit)

    @SHELL_STAND_INS
    def test_a_node_or_sdk_other_than_the_pin_fails_the_row(self):
        """Job: contract: coverage-tools-statics.md, node --version must equal v26.13.0 and dotnet --version
        10.0.303"""
        for name, options, stack, actual in (('node', {'node': 'v26.12.0'}, 'node', 'v26.12.0'),
                                             ('sdk', {'sdk': '11.0.101'}, 'sdk', '11.0.101')):
            with self.subTest(name):
                judged, errors = self.collect(**options)

                self.assertEqual([stack], list(errors))
                self.assertEqual(actual, errors[stack]['actual'])
                self.assertEqual(2, judged.exit)

    def test_a_restored_closure_that_differs_from_the_lock_fails_the_row(self):
        """Job: contract: coverage-tools-measurement.md, the row fails closed if the resolved NuGet closure
        differs from obj/project.assets.json"""
        assets = {'libraries': {'Microsoft.CodeAnalysis/4.14.0': {'type': 'package', 'sha512': 'hash-b'}}}

        judged, errors = self.collect(assets=assets)

        self.assertEqual(['dotnet'], list(errors))
        self.assertEqual(2, judged.exit)


if __name__ == '__main__':
    unittest.main()
