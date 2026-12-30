"""lint/build-programs.sh, which builds the native programs of a release on Linux and macOS."""
import os
import shutil
import subprocess
import tarfile
import tempfile
import unittest
from pathlib import Path

from workflow_fixtures import ROOT

# A dotnet that writes what the real one would, and fails when it meets another platform's output.
DOTNET = r"""#!/usr/bin/env bash
set -euo pipefail
echo "$*" >> calls
verb="$1"
while [ "$1" != -r ]; do shift; done
platform="$2"
[ "$platform" != "${BROKEN:-}" ] || exit 3
if [ "$verb" = publish ]; then
  [ ! -e obj ] && [ ! -e publish ] || { echo "a used folder" >&2; exit 4; }
  mkdir -p obj bin publish nupkg
  echo "$platform" | tee obj/platform > publish/dydo
else
  [ "$(cat obj/platform)" = "$platform" ] || { echo "packs another platform's program" >&2; exit 5; }
  cp publish/dydo "nupkg/dydo.$platform.4.0.0.nupkg"
fi
"""


@unittest.skipIf(os.name == "nt", "it runs on Linux and macOS")
class BuildProgramsTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        (self.root / "lint").mkdir()
        shutil.copy(ROOT / "lint/build-programs.sh", self.root / "lint")
        (self.root / "bin-of-the-test").mkdir()
        dotnet = self.root / "bin-of-the-test/dotnet"
        dotnet.write_text(DOTNET, encoding="utf-8")
        dotnet.chmod(0o755)
        # The image Linux programs are built in: its first argument is the platform, the rest goes to dotnet.
        (self.root / "lint/linux-dotnet.sh").write_text('shift\necho in the image >> calls\nexec dotnet "$@"\n', encoding="utf-8")

    def build(self, *platforms, broken=""):
        path = f"{self.root / 'bin-of-the-test'}{os.pathsep}{os.environ['PATH']}"
        return subprocess.run(["bash", str(self.root / "lint/build-programs.sh"), *platforms], capture_output=True, text=True,
                              check=False, env={**os.environ, "PATH": path, "BROKEN": broken})

    def test_one_mac_builds_both_programs_each_from_its_own_output(self):
        """Job: contract: DYD-4823, an archive and a package for each platform, never with another platform's program in it."""
        (self.root / "obj").mkdir()
        done = self.build("osx-arm64", "osx-x64")
        self.assertEqual(0, done.returncode, done.stderr)
        for platform in ("osx-arm64", "osx-x64"):
            with self.subTest(platform=platform):
                with tarfile.open(self.root / f"dydo-{platform}.tar.gz") as archive:
                    self.assertEqual(platform, archive.extractfile("./dydo").read().decode().strip())
                self.assertEqual(platform, (self.root / f"nupkg/dydo.{platform}.4.0.0.nupkg").read_text(encoding="utf-8").strip())
        calls = (self.root / "calls").read_text(encoding="utf-8").splitlines()
        self.assertEqual(["publish DynaDocs.csproj -c Release -r osx-arm64 --self-contained -o publish",
                          "pack DynaDocs.csproj -c Release -r osx-arm64 -p:PlatformPackages=true -o nupkg"], calls[:2])
        self.assertNotIn("in the image", calls)

    def test_a_linux_program_is_built_in_the_image(self):
        """Job: contract: DYD-4871, a program linked on the runner needs the runner's newer glibc."""
        done = self.build("linux-arm64")
        self.assertEqual(0, done.returncode, done.stderr)
        self.assertEqual(2, (self.root / "calls").read_text(encoding="utf-8").splitlines().count("in the image"))

    def test_a_program_that_fails_stops_the_job(self):
        """Job: trap: a loop that went on after the first failure would end green with one program missing."""
        for broken in ("osx-arm64", "osx-x64"):
            with self.subTest(broken=broken):
                self.assertNotEqual(0, self.build("osx-arm64", "osx-x64", broken=broken).returncode)
                self.assertFalse((self.root / f"dydo-{broken}.tar.gz").exists())
                for made in self.root.glob("dydo-*.tar.gz"):
                    made.unlink()
        for wrong in ((), ("win-x64",)):
            with self.subTest(platforms=wrong):
                self.assertEqual(1, self.build(*wrong).returncode)


if __name__ == "__main__":
    unittest.main()
