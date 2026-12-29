"""release.yml: what its machines wait for, and what they hand on to the jobs that publish."""
import fnmatch
import re
import unittest

from workflow_fixtures import ROOT
from workflow_reading import jobs


class ReleaseUploadTests(unittest.TestCase):
    def test_only_the_archives_that_were_checked_can_be_published(self):
        """Job: trap: DYD-5233, a build uploaded every archive in its folder, so a stray dydo-test.zip would have been published unchecked."""
        workflow = jobs(ROOT / ".github/workflows/release.yml")
        uploads = {name: [step["with"] for step in job["steps"] if "upload-artifact" in step.get("uses", "")] for name, job in workflow.items()}
        [archives] = [upload for upload in uploads["build"] if upload["name"].startswith("dydo-")]
        self.assertEqual("${{ matrix.archives }}", archives["path"])
        sent = []
        for entry in workflow["build"]["strategy"]["matrix"]["include"]:
            built = [f"dydo-{platform}.{'zip' if platform.startswith('win') else 'tar.gz'}" for platform in entry["platforms"].split()]
            folder = [*built, "dydo-test.zip", "dydo-test.tar.gz", "dydo-osx-x64.tar.gz.old"]
            with self.subTest(machine=entry["name"]):
                self.assertEqual(built, [file for file in folder if any(fnmatch.fnmatch(file, path) for path in entry["archives"].split())])
            sent += entry["archives"].split()
        # Each archive has one maker, and the package check names every one.
        check = next(step["run"] for step in workflow["lint-packages"]["steps"] if "archives" in step.get("run", ""))
        named = [f"dydo-{platform}.tar.gz" for platform in re.search(r"dydo-\{(.*?)\}\.tar\.gz", check)[1].split(",")] + re.findall(r"dydo-[\w-]+\.zip", check)
        self.assertEqual(sorted(named), sorted(sent))
        # What `release` takes besides them is the plugin, which the same job checked.
        [taken] = [step["with"]["pattern"] for step in workflow["release"]["steps"] if "download-artifact" in step.get("uses", "")]
        self.assertEqual(["dydo-program-${{ matrix.name }}", "dydo-eslint-plugin"],
                         [upload["name"] for found in uploads.values() for upload in found if fnmatch.fnmatch(upload["name"], taken)])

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
