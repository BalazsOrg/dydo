"""lint/check-packages.sh, the release's check of the archives and of dydo's NuGet packages."""
import io
import os
import shutil
import subprocess
import tarfile
import tempfile
import unittest
import zipfile
from pathlib import Path

from workflow_fixtures import ROOT


@unittest.skipIf(os.name == "nt", "the check runs in bash on Linux")
class ArchiveNoticesTests(unittest.TestCase):
    DOTNET = "third-party-notices/dotnet-third-party-notices.txt"
    PARTS = ("zlib-ng", "libunwind based code", "xxHash")

    SETTINGS = "tools/{}/DotnetToolSettings.xml"
    NAMED = "".join(f'<RuntimeIdentifierPackage RuntimeIdentifier="{platform}" Id="dydo.{platform}" />\n' for platform in (
        "linux-x64", "linux-arm64", "osx-x64", "osx-arm64", "linux-musl-x64", "linux-musl-arm64", "any"))
    # Each shape the release ships, with the files that make it one, its program or its name first.
    SHAPES = {"dydo-linux-x64.tar.gz": {"dydo": ""}, "dydo-win-x64.zip": {"dydo.exe": ""},
              "dydo.4.0.0.nupkg": {"dydo.nuspec": "", SETTINGS.format("net10.0/any"): NAMED},
              "dydo.any.4.0.0.nupkg": {"tools/net10.0/any/dydo.dll": "", "dydo.any.nuspec": "",
                                       SETTINGS.format("net10.0/any"): '<Command EntryPoint="dydo.dll" Runner="dotnet" />'},
              "dydo.osx-arm64.4.0.0.nupkg": {"tools/net10.0/osx-arm64/dydo": "", "dydo.osx-arm64.nuspec": "",
                                             SETTINGS.format("net10.0/osx-arm64"): '<Command EntryPoint="dydo" Runner="executable" />'}}

    def check(self, name, change=lambda files: None):
        files = {**{path: text.encode() for path, text in self.SHAPES[name].items()}, "LICENSE": (ROOT / "LICENSE").read_bytes(),
                 self.DOTNET: "".join(f"License notice for {part}\r\n" for part in self.PARTS).encode()}
        files.update({f"third-party-notices/{path.name}": path.read_bytes() for path in (ROOT / "third-party-notices").glob("*.md")})
        change(files)
        with tempfile.TemporaryDirectory() as folder:
            archive = Path(folder) / name
            if name.endswith(".tar.gz"):
                with tarfile.open(archive, "w:gz") as opened:
                    for path, content in files.items():
                        entry = tarfile.TarInfo(f"./{path}")
                        entry.size = len(content)
                        opened.addfile(entry, io.BytesIO(content))
            else:
                with zipfile.ZipFile(archive, "w") as opened:
                    for path, content in files.items():
                        opened.writestr(path, content)
            return subprocess.run(["bash", str(ROOT / "lint/check-packages.sh"), str(archive)], capture_output=True, text=True, check=False)

    def test_an_archive_with_the_licence_and_every_notice_passes(self):
        """Job: contract: DYD-4571, a complete release archive or package passes."""
        for name in self.SHAPES:
            with self.subTest(name=name):
                done = self.check(name)
                self.assertEqual(0, done.returncode, done.stderr)

    def test_an_archive_that_lacks_a_notice_fails_and_names_it(self):
        """Job: trap: DYD-4571, the 3.6.0 archives held the program alone, and nothing noticed."""
        cases = {f"lacks {path}": lambda files, path=path: files.pop(path) for path in ("LICENSE", self.DOTNET, "third-party-notices/elkjs.md")}
        cases["holds another third-party-notices/elkjs.md"] = lambda files: files.update({"third-party-notices/elkjs.md": b"# elkjs\n"})
        cases["holds another LICENSE"] = lambda files: files.update({"LICENSE": b""})
        # ASP.NET Core's pack has notices too, for other code: the first draft of the packing took those.
        for part in self.PARTS:
            cases[f"holds no notice for {part}"] = lambda files, part=part: files.update(
                {self.DOTNET: files[self.DOTNET].replace(f"License notice for {part}\r\n".encode(), b"")})
        for name in self.SHAPES:
            for words, change in cases.items():
                with self.subTest(name=name, case=words):
                    done = self.check(name, change)
                    self.assertEqual(1, done.returncode, done.stdout)
                    self.assertIn(words, done.stderr)

    def test_an_archive_without_the_program_fails(self):
        """Job: trap: DYD-4595, notices alone are no release."""
        for name in self.SHAPES.keys() - {"dydo.4.0.0.nupkg"}:
            with self.subTest(name=name):
                done = self.check(name, lambda files, name=name: files.pop(next(iter(self.SHAPES[name]))))
                self.assertEqual(1, done.returncode, done.stdout)
                self.assertIn("holds no dydo program", done.stderr)

    def test_a_package_that_dotnet_tool_would_misread_fails(self):
        """Job: trap: DYD-4871, a pack without its switch or in a used folder: dydo names no platforms, or a native
        package runs on the installed .NET or carries 43 MB of debug symbols."""
        pointer, native = self.SETTINGS.format("net10.0/any"), self.SETTINGS.format("net10.0/osx-arm64")
        portable = self.SHAPES["dydo.any.4.0.0.nupkg"][pointer].encode()
        cases = [("dydo.4.0.0.nupkg", {pointer: portable}, "does not name exactly"),
                 ("dydo.4.0.0.nupkg", {pointer: self.NAMED.replace("linux-musl-x64", "win-x64").encode()}, "does not name exactly"),
                 ("dydo.osx-arm64.4.0.0.nupkg", {native: portable}, "does not start a native program"),
                 ("dydo.osx-arm64.4.0.0.nupkg", {"tools/net10.0/osx-arm64/dydo.dbg": b""}, "holds debug symbols")]
        for name, change, words in cases:
            with self.subTest(name=name, case=words):
                done = self.check(name, lambda files, change=change: files.update(change))
                self.assertEqual(1, done.returncode, done.stdout)
                self.assertIn(words, done.stderr)

    def test_a_linux_program_that_needs_a_newer_glibc_than_dotnet_supports_fails(self):
        """Job: trap: DYD-4871, a program linked on the runner itself needed glibc 2.34 and did not start on Red Hat 8."""
        # The runner's own shell was linked against the runner's glibc.
        program = Path(shutil.which("sh")).read_bytes()
        done = self.check("dydo-linux-x64.tar.gz", lambda files: files.update({"dydo": program}))
        self.assertEqual(1, done.returncode, done.stdout)
        self.assertRegex(done.stderr, r"needs GLIBC_2\.\d+; build it with lint/linux-dotnet\.sh")


if __name__ == "__main__":
    unittest.main()
