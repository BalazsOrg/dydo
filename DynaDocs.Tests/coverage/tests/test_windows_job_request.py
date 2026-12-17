"""The Windows Job Object owner's request checks, at `windows_job.py`'s command line on Linux
(coverage-tools-coverage.md `csharp-coverage`, coverage-tools-provisioning.md, the DYD-3379 re-cut).

The owner reads one request on stdin. Its configuration checks come before its Windows-runtime check, so
Linux reaches them: a request whose keys, version or configuration digest do not verify is refused for
that, while an intact request reaches the runtime check and is refused there instead. Every refusal
launches nothing, creates no output folder and exits 2. The rows tell the two refusals apart by their
errors differing, never by wording."""
import json
import subprocess
import sys
import unittest

from platform_fixtures import TOOLS, Scratch


@unittest.skipUnless(sys.platform == 'linux', 'off Windows the owner refuses every request; on Windows it launches')
class WindowsJobRequestTests(unittest.TestCase):
    def setUp(self):
        import windows_job
        self.scratch = Scratch(self)
        self.output = self.scratch.path / 'owner-output'
        self.marker = self.scratch.path / 'launched'
        self.request = windows_job.request([sys.executable, '-c', f'open({str(self.marker)!r}, "w")'],
                                           self.scratch.path, self.output)

    def owner(self, value, *args):
        """The owner's exit and result for `value` on stdin; it must have launched nothing."""
        run = subprocess.run([sys.executable, '-E', '-s', str(TOOLS / 'windows_job.py'), *args],
                             input=json.dumps(value), cwd=self.scratch.path, env=self.scratch.environment(),
                             capture_output=True, text=True, timeout=60)
        result = json.loads(run.stdout.strip().splitlines()[-1])
        self.assertEqual(2, run.returncode, run.stdout)
        self.assertEqual((False, 'not_started'), (result['complete'], result['launch_state']))
        self.assertFalse(self.marker.exists(), 'the owner launched the request')
        self.assertFalse(self.output.exists(), 'the owner made the output folder')
        return result

    def rehashed(self, change):
        """The intact request changed by `change`, its configuration digest recomputed over the change."""
        import windows_job
        value = dict(self.request)
        change(value)
        value['config_sha256'] = windows_job.config_hash(value)
        return value

    def test_an_intact_request_passes_its_configuration_checks_and_is_refused_off_windows(self):
        """Job: contract: coverage-tools-provisioning.md, the native Job Object owner is Windows's: on Linux an
        intact request is refused without launching, exit 2, by a check other than its configuration's"""
        intact = self.owner(self.request)['error_message']
        tampered = self.owner({**self.request, 'argv': [sys.executable, '-c', 'pass']})['error_message']
        self.assertTrue(intact)
        self.assertNotEqual(tampered, intact)

    def test_a_request_whose_configuration_does_not_verify_is_refused_for_it(self):
        """Job: contract: coverage-tools-provisioning.md, the owner refuses a request whose keys, version or
        configuration digest do not verify, before its runtime check, launching nothing, exit 2"""
        intact = self.owner(self.request)['error_message']
        cases = {'an extra key': self.rehashed(lambda value: value.update(extra=1)),
                 'a missing key': self.rehashed(lambda value: value.pop('teardown_seconds')),
                 'version 2': self.rehashed(lambda value: value.update(version=2)),
                 'version true': self.rehashed(lambda value: value.update(version=True)),
                 'argv changed after hashing': {**self.request, 'argv': [sys.executable, '-c', 'pass']},
                 'digest changed': {**self.request, 'config_sha256': '0' * 64}}
        refusals = {}
        for name, value in cases.items():
            with self.subTest(name):
                refusals[name] = self.owner(value)['error_message']
                self.assertNotEqual(intact, refusals[name])
        self.assertEqual(1, len(set(refusals.values())), refusals)

    def test_a_request_that_is_not_an_object_and_a_preflight_off_windows_exit_2(self):
        """Job: contract: coverage-tools-provisioning.md, the owner reads one request object; anything else, and
        its preflight off Windows, is refused with exit 2 and nothing launched"""
        self.owner(['not', 'an', 'object'])
        self.owner({}, '--preflight')


if __name__ == '__main__':
    unittest.main()
