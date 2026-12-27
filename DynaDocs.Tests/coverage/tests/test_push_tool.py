"""lint/push-tool.sh, the release's push of dydo's NuGet packages, against a stand-in for `dotnet` and its feed."""
import os
import subprocess
import tempfile
import unittest
import zipfile
from pathlib import Path

from workflow_fixtures import ROOT

PLATFORMS = ["dydo.linux-x64", "dydo.osx-arm64", "dydo.any"]
# Takes `nuget push <file>` and `package download <name>@<version> ... --output <folder>`, and writes down what it did with each.
DOTNET = """#!/bin/sh
if [ "$1" = nuget ]; then
  name="$(basename "$3" .1.0.0.nupkg)"
  [ "$name" != "$REFUSED" ] || exit 1
  echo "push $name" >> "$LOG"
else
  name="${3%@*}"
  if [ "$name" = "$LATE" ] && [ "$(grep -c "wait $name" "$LOG")" -lt "$LOOKS" ]; then echo "wait $name" >> "$LOG"; exit 1; fi
  echo "found $name" >> "$LOG"
  while [ "$1" != --output ]; do shift; done
  mkdir -p "$2" && cp "$FEED/$name.1.0.0.nupkg" "$2/"
fi
"""


@unittest.skipIf(os.name == "nt", "the release pushes from bash on Linux")
class PushToolTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.packages, self.log = self.root / "packages", self.root / "log"
        self.packages.mkdir()
        self.log.touch()
        for name, text in (("dotnet", DOTNET), ("sleep", "#!/bin/sh\n")):
            (self.root / name).write_text(text, encoding="utf-8")
            (self.root / name).chmod(0o755)
        self.feed = self.root / "feed"
        self.feed.mkdir()
        for name in PLATFORMS:
            self.package(self.packages, name, b"program")
            # nuget.org adds its signature to what it hands out.
            self.package(self.feed, name, b"program", {".signature.p7s": b"nuget.org"})
        with zipfile.ZipFile(self.packages / "dydo.1.0.0.nupkg", "w") as package:
            package.writestr("tools/net10.0/any/DotnetToolSettings.xml", "".join(
                f'<RuntimeIdentifierPackage RuntimeIdentifier="{name[5:]}" Id="{name}" />\n' for name in PLATFORMS))

    @staticmethod
    def package(folder, name, program, more=None):
        with zipfile.ZipFile(folder / f"{name}.1.0.0.nupkg", "w") as package:
            for path, content in {**(more or {}), f"{name}.nuspec": b"", f"tools/net10.0/{name[5:]}/dydo": program}.items():
                package.writestr(path, content)

    def push(self, **feed):
        done = subprocess.run(
            ["bash", str(ROOT / "lint/push-tool.sh"), str(self.packages), "1.0.0", "feed"], capture_output=True, text=True, check=False,
            env={"PATH": f"{self.root}:{os.environ['PATH']}", "LOG": str(self.log), "FEED": str(self.feed), "NUGET_API_KEY": "key",
                 "REFUSED": "", "LATE": "", "LOOKS": "0", **feed})
        return done, self.log.read_text(encoding="utf-8").splitlines()

    def test_dydo_goes_last_once_the_feed_hands_out_every_platform_package(self):
        """Job: contract: DYD-4871, `dotnet tool` fails for a user who meets a dydo whose platform package is not there yet."""
        done, log = self.push(LATE="dydo.osx-arm64", LOOKS="2")
        self.assertEqual(0, done.returncode, done.stderr)
        self.assertEqual([f"push {name}" for name in PLATFORMS], log[:3])
        self.assertEqual(["wait dydo.osx-arm64"] * 2, [line for line in log if line.startswith("wait")])
        self.assertEqual({f"found {name}" for name in PLATFORMS}, {line for line in log if line.startswith("found")})
        self.assertEqual("push dydo", log[-1])

    def test_a_release_that_stops_half_way_never_pushes_dydo(self):
        """Job: contract: DYD-4871, a half-finished release leaves every user on the version they have."""
        (self.packages / "dydo.any.1.0.0.nupkg").rename(self.root / "held")
        done, log = self.push()
        self.assertEqual((1, []), (done.returncode, log), "a package is missing")
        self.assertIn("lacks dydo.any.1.0.0.nupkg", done.stderr)
        (self.root / "held").rename(self.packages / "dydo.any.1.0.0.nupkg")
        for case, feed in (("the feed refuses one", {"REFUSED": "dydo.osx-arm64"}),
                           ("the feed never hands one out", {"LATE": "dydo.any", "LOOKS": "1000"})):
            with self.subTest(case=case):
                done, log = self.push(**feed)
                self.assertEqual(1, done.returncode, done.stdout)
                self.assertIn("push dydo.linux-x64", log)
                self.assertNotIn("push dydo", log)

    def test_a_version_that_is_already_there_from_another_build_stops_the_release(self):
        """Job: trap: DYD-4956, a rerun with the build skipped the packages of the first run, and dydo would have named a mix of two builds."""
        for case, program, more in (("another program", b"other build", {}), ("one more file", b"program", {"extra": b""})):
            with self.subTest(case=case):
                self.log.write_text("", encoding="utf-8")
                self.package(self.feed, "dydo.osx-arm64", program, more)
                done, log = self.push()
                self.assertEqual(1, done.returncode, done.stdout)
                self.assertIn("already has another dydo.osx-arm64 1.0.0", done.stderr)
                self.assertNotIn("push dydo", log)


if __name__ == "__main__":
    unittest.main()
