"""lint/check-packages.sh, the release's check of the archives and of dydo's NuGet packages."""
import hashlib
import io
import json
import os
import re
import shutil
import struct
import subprocess
import tarfile
import tempfile
import unittest
import zipfile
from pathlib import Path

from workflow_fixtures import ROOT

DOTNET = "third-party-notices/dotnet-third-party-notices.txt"
NOTICES = {"runtime": b"The runtime's notices\r\nMIT\r\n", "hashing": b"System.IO.Hashing's notices\r\nMIT\r\n"}
PLATFORMS = ("linux-x64", "linux-arm64", "osx-x64", "osx-arm64", "linux-musl-x64", "linux-musl-arm64", "any")
SETTINGS = "tools/net10.0/{}/DotnetToolSettings.xml"
PE = b"MZ" + bytes(58) + struct.pack("<I", 64) + b"PE\0\0"


def elf(machine, glibc):
    """This system's shell, a real Linux program, made to name another processor and glibc. The check never runs it."""
    program = bytearray(re.sub(rb"GLIBC_2\.\d\d", b"GLIBC_" + glibc, Path(shutil.which("sh")).read_bytes()))
    program[18:20] = machine
    return bytes(program)


def programs():
    return {"linux-x64": elf(b"\x3e\0", b"2.17"), "linux-arm64": elf(b"\xb7\0", b"2.17"),
            "osx-x64": bytes.fromhex("cffaedfe07000001") + bytes(24), "osx-arm64": bytes.fromhex("cffaedfe0c000001") + bytes(24),
            "win-x64": PE + b"\x64\x86", "any": PE + b"\x4c\x01"}


@unittest.skipIf(os.name == "nt", "the check runs in bash on Linux")
class PackageCheckTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        folder = tempfile.TemporaryDirectory()
        cls.addClassCleanup(folder.cleanup)
        cls.root = Path(folder.name)
        (cls.root / "lint").mkdir()
        shutil.copy(ROOT / "lint/check-packages.sh", cls.root / "lint")
        for name in ("LICENSE", "third-party-notices"):
            (cls.root / name).symlink_to(ROOT / name)
        (cls.root / "lint/dotnet-notices.sha256").write_text("".join(
            f"{hashlib.sha256(text.replace(b'\r', b'')).hexdigest()} {kind} its package\n" for kind, text in NOTICES.items()), encoding="utf-8")
        cls.programs = programs()
        native = {platform: {f"tools/net10.0/{platform}/dydo": cls.programs[platform], f"dydo.{platform}.nuspec": b"",
                             SETTINGS.format(platform): b'<Command EntryPoint="dydo" Runner="executable" />'} for platform in PLATFORMS[:4]}
        managed = {platform: {f"tools/net10.0/{platform}/dydo.dll": PE, f"tools/net10.0/{platform}/Markdig.dll": PE,
                              f"tools/net10.0/{platform}/cs/Lib.resources.dll": PE, f"dydo.{platform}.nuspec": b"",
                              f"tools/net10.0/{platform}/dydo.runtimeconfig.json": b'"name": "Microsoft.NETCore.App"',
                              f"tools/net10.0/{platform}/dydo.deps.json": json.dumps({"runtime": {
                                  "dydo.dll": {}, "lib/net9.0/Markdig.dll": {}, "lib/net8.0/cs/Lib.resources.dll": {}}}).encode(),
                              SETTINGS.format(platform): b'<Command EntryPoint="dydo.dll" Runner="dotnet" />'} for platform in PLATFORMS[4:]}
        pointer = "".join(f'<RuntimeIdentifierPackage RuntimeIdentifier="{platform}" Id="dydo.{platform}" />\n' for platform in PLATFORMS)
        # Everything the release ships, under its name.
        cls.shipped = {
            "dydo.4.0.0.nupkg": {"dydo.nuspec": b"", SETTINGS.format("any"): pointer.encode(), DOTNET: NOTICES["hashing"]},
            **{f"dydo.{platform}.4.0.0.nupkg": {**files, DOTNET: NOTICES["runtime"]} for platform, files in native.items()},
            **{f"dydo.{platform}.4.0.0.nupkg": {**files, DOTNET: NOTICES["hashing"]} for platform, files in managed.items()},
            **{f"dydo-{platform}.tar.gz": {"dydo": cls.programs[platform], DOTNET: NOTICES["runtime"]} for platform in PLATFORMS[:4]},
            "dydo-win-x64.zip": {"dydo.exe": cls.programs["win-x64"], DOTNET: NOTICES["runtime"]}}

    def check(self, name, change=None):
        """The check of one shipped file, after `change` replaced, added or (with None) took out files in it."""
        notices = {f"third-party-notices/{path.name}": path.read_bytes() for path in (ROOT / "third-party-notices").glob("*.md")}
        files = {**self.shipped[name], "LICENSE": (ROOT / "LICENSE").read_bytes(), **notices, **(change or {})}
        files = {path: content for path, content in files.items() if content is not None}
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
            return subprocess.run(["bash", str(self.root / "lint/check-packages.sh"), str(archive)], capture_output=True, text=True, check=False)

    def refused(self, name, change, words):
        with self.subTest(name=name, words=words):
            done = self.check(name, change)
            self.assertEqual(1, done.returncode, done.stdout)
            self.assertIn(words, done.stderr)

    def test_everything_the_release_ships_passes(self):
        """Job: contract: DYD-4571 and DYD-4948, a complete release archive or package passes."""
        for name in self.shipped:
            with self.subTest(name=name):
                done = self.check(name)
                self.assertEqual(0, done.returncode, done.stderr)

    def test_a_missing_or_changed_licence_text_fails(self):
        """Job: trap: DYD-4571, the 3.6.0 archives held the program alone; DYD-4948, only the headings of .NET's notices were read."""
        for name, kind, other in (("dydo-linux-x64.tar.gz", "runtime", "hashing"), ("dydo-win-x64.zip", "runtime", "hashing"),
                                  ("dydo.osx-x64.4.0.0.nupkg", "runtime", "hashing"), ("dydo.any.4.0.0.nupkg", "hashing", "runtime"),
                                  ("dydo.4.0.0.nupkg", "hashing", "runtime")):
            for path in ("LICENSE", DOTNET, "third-party-notices/elkjs.md"):
                self.refused(name, {path: None}, f"lacks {path}")
            self.refused(name, {"LICENSE": b""}, "holds another LICENSE")
            self.refused(name, {"third-party-notices/elkjs.md": b"# elkjs\n"}, "holds another third-party-notices/elkjs.md")
            for text in (NOTICES[other], NOTICES[kind].replace(b"MIT", b"")):
                self.refused(name, {DOTNET: text}, f"not the {kind} text")

    def test_a_program_that_does_not_start_on_its_platform_fails(self):
        """Job: trap: DYD-4948, the x64 program in the arm64 package, a Mac program in a Linux one, an empty and a cut-off
        program all passed."""
        for name, path, platform in [(f"dydo.{platform}.4.0.0.nupkg", f"tools/net10.0/{platform}/dydo", platform) for platform in PLATFORMS[:4]] + [
                (f"dydo-{platform}.tar.gz", "dydo", platform) for platform in PLATFORMS[:4]] + [("dydo-win-x64.zip", "dydo.exe", "win-x64")]:
            for other, program in self.programs.items():
                if other != platform:
                    self.refused(name, {path: program}, f"no program for {platform}")
            self.refused(name, {path: b""}, f"no program for {platform}; it starts with nothing")
            self.refused(name, {path: None}, "holds no dydo program")
        for name, path in (("dydo.linux-arm64.4.0.0.nupkg", "tools/net10.0/linux-arm64/dydo"), ("dydo-linux-x64.tar.gz", "dydo")):
            whole = self.shipped[name][path]
            self.refused(name, {path: whole[:len(whole) // 2]}, "a program readelf cannot read")
            self.refused(name, {path: whole.replace(b"GLIBC_", b"OTHER_")}, "does not say which glibc it needs")
            # DYD-4871: a program linked on the runner itself needed glibc 2.34 and did not start on Red Hat 8.
            self.refused(name, {path: whole.replace(b"GLIBC_2.17", b"GLIBC_2.34")}, "needs GLIBC_2.34; build it with lint/linux-dotnet.sh")

    def test_a_package_that_cannot_start_on_the_installed_dotnet_fails(self):
        """Job: trap: DYD-4948, dydo.any without dydo.runtimeconfig.json passed, installed and did not start."""
        for platform in PLATFORMS[4:]:
            name, folder = f"dydo.{platform}.4.0.0.nupkg", f"tools/net10.0/{platform}"
            for path in ("dydo.dll", "dydo.runtimeconfig.json", "dydo.deps.json", "Markdig.dll", "cs/Lib.resources.dll"):
                self.refused(name, {f"{folder}/{path}": None}, f"lacks {folder}/{path}")
            self.refused(name, {f"{folder}/Markdig.dll": b""}, "no program for any; it starts with nothing")
            self.refused(name, {f"{folder}/dydo.runtimeconfig.json": b""}, "names no .NET runtime")
            self.refused(name, {f"{folder}/dydo.deps.json": b""}, "names no assembly")

    def test_a_package_that_dotnet_tool_would_misread_fails(self):
        """Job: trap: DYD-4871, a pack without its switch or in a used folder: dydo names no platforms, or a native
        package runs on the installed .NET or carries 43 MB of debug symbols."""
        portable = self.shipped["dydo.any.4.0.0.nupkg"][SETTINGS.format("any")]
        named = self.shipped["dydo.4.0.0.nupkg"][SETTINGS.format("any")]
        self.refused("dydo.4.0.0.nupkg", {SETTINGS.format("any"): portable}, "does not name exactly")
        self.refused("dydo.4.0.0.nupkg", {SETTINGS.format("any"): named.replace(b"linux-musl-x64", b"win-x64")}, "does not name exactly")
        self.refused("dydo.osx-arm64.4.0.0.nupkg", {SETTINGS.format("osx-arm64"): portable}, "does not start a native program")
        self.refused("dydo.osx-arm64.4.0.0.nupkg", {"tools/net10.0/osx-arm64/dydo.dbg": b""}, "holds debug symbols")


if __name__ == "__main__":
    unittest.main()
