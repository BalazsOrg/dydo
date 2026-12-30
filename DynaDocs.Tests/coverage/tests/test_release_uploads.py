"""release.yml: what its machines wait for, and what they hand on to the jobs that publish."""
import fnmatch
import re
import unittest

from workflow_fixtures import ROOT
from workflow_reading import jobs


def transfers(job, action):
    """What each step of a job that uploads or downloads an artifact is given."""
    return [step["with"] for step in job["steps"] if f"{action}-artifact" in step.get("uses", "")]


def archive(platform):
    return f"dydo-{platform}.{'zip' if platform.startswith('win') else 'tar.gz'}"


class ReleaseUploadTests(unittest.TestCase):
    def setUp(self):
        self.workflow = jobs(ROOT / ".github/workflows/release.yml")
        self.machines = self.workflow["build"]["strategy"]["matrix"]["include"]

    def test_only_the_archives_that_were_checked_can_be_published(self):
        """Job: trap: DYD-5233, a build uploaded every archive in its folder, so a stray dydo-test.zip would have been published unchecked."""
        [archives] = [upload for upload in transfers(self.workflow["build"], "upload") if upload["name"].startswith("dydo-")]
        self.assertEqual("${{ matrix.archives }}", archives["path"])
        for machine in self.machines:
            built, wanted = [archive(platform) for platform in machine["platforms"].split()], machine["archives"].split()
            folder = [*built, "dydo-test.zip", "dydo-test.tar.gz", "dydo-osx-x64.tar.gz.old"]
            with self.subTest(machine=machine["name"]):
                self.assertEqual(built, [file for file in folder if any(fnmatch.fnmatch(file, path) for path in wanted)])

    def test_each_archive_has_one_maker_and_the_package_check_names_it(self):
        """Job: trap: DYD-5233, two machines that upload one file name leave it open which of the two is published."""
        check = next(step["run"] for step in self.workflow["lint-packages"]["steps"] if "archives" in step.get("run", ""))
        packed = re.search(r"dydo-\{(.*?)\}\.tar\.gz", check)[1].split(",")
        named = [archive(platform) for platform in packed] + re.findall(r"dydo-[\w-]+\.zip", check)
        self.assertEqual(sorted(named), sorted(file for machine in self.machines for file in machine["archives"].split()))

    def test_the_release_takes_only_the_archives_and_the_plugin(self):
        """Job: trap: DYD-5233, `release` publishes every artifact whose name it takes; the plugin's was checked by the job that uploads it."""
        [taken] = [download["pattern"] for download in transfers(self.workflow["release"], "download")]
        uploads = [upload["name"] for job in self.workflow.values() for upload in transfers(job, "upload")]
        self.assertEqual(["dydo-program-${{ matrix.name }}", "dydo-eslint-plugin"], fnmatch.filter(uploads, taken))

    def test_a_build_without_a_machine_holds_up_nothing_that_can_run(self):
        """Job: trap: DYD-4242, GitHub had no Mac for a build, and the two hours of validation waited for it, seven hours on 28 December."""
        workflow = jobs(ROOT / ".github/workflows/release.yml")
        self.assertEqual("viewer", workflow["validation"]["needs"])
        taken = [step["with"].get("name") for step in workflow["validation"]["steps"] if "download-artifact" in step.get("uses", "")]
        self.assertEqual(["viewer-dist"], taken, "all it takes from another job is the viewer's")
        # GitHub seldom has a Mac free, so a build asks for one, not for one per program.
        self.assertEqual(["osx-arm64 osx-x64"], [entry["platforms"] for entry in workflow["build"]["strategy"]["matrix"]["include"] if "macos" in entry["os"]])

    def test_a_repeated_job_can_upload_again(self):
        """Job: contract: a job that failed after an upload can run again alone: without `overwrite`, a name that is taken fails it."""
        for name, job in jobs(ROOT / ".github/workflows/release.yml").items():
            for step in job["steps"]:
                if "upload-artifact" in step.get("uses", ""):
                    with self.subTest(job=name, step=step["name"]):
                        self.assertEqual("true", step["with"].get("overwrite"))


if __name__ == "__main__":
    unittest.main()
