"""lint/push-tool.sh, the release's push of dydo's NuGet packages, against a stand-in for `dotnet` and its feed."""
import os
import subprocess
import tempfile
import unittest
import zipfile
from pathlib import Path

from workflow_fixtures import ROOT

PLATFORMS = ["dydo.linux-x64", "dydo.osx-arm64", "dydo.any"]
# Takes `nuget push <file>` and `package download <name>@<version>`, and writes down what it did with each.
DOTNET = """#!/bin/sh
if [ "$1" = nuget ]; then
  name="$(basename "$3" .1.0.0.nupkg)"
  [ "$name" != "$REFUSED" ] || exit 1
  echo "push $name" >> "$LOG"
else
  name="${3%@*}"
  if [ "$name" = "$LATE" ] && [ "$(grep -c "wait $name" "$LOG")" -lt "$LOOKS" ]; then echo "wait $name" >> "$LOG"; exit 1; fi
  echo "found $name" >> "$LOG"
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
        for name in PLATFORMS:
            (self.packages / f"{name}.1.0.0.nupkg").touch()
        with zipfile.ZipFile(self.packages / "dydo.1.0.0.nupkg", "w") as package:
            package.writestr("tools/net10.0/any/DotnetToolSettings.xml", "".join(
                f'<RuntimeIdentifierPackage RuntimeIdentifier="{name[5:]}" Id="{name}" />\n' for name in PLATFORMS))

    def push(self, **feed):
        done = subprocess.run(
            ["bash", str(ROOT / "lint/push-tool.sh"), str(self.packages), "1.0.0", "feed"], capture_output=True, text=True, check=False,
            env={"PATH": f"{self.root}:{os.environ['PATH']}", "LOG": str(self.log), "NUGET_API_KEY": "key",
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


if __name__ == "__main__":
    unittest.main()
