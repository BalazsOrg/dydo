"""The release's own gates: the pins check, the static verdict on the changed files, and the jobs that publish."""
import contextlib
import fnmatch
import io
import json
import os
import re
import subprocess
import sys
import tarfile
import tempfile
import unittest
import zipfile
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import release_pins
import release_static
from workflow_fixtures import ROOT
from workflow_reading import jobs

OWNER = "BalazsOrg/dydo"
PAGE = "dydo/project/changelog/dydo-4-0-0-rework.md"
OLD_PAGE = "dydo/project/changelog/dydo-3-6-0-merge.md"
NOTES = "https://github.com/x/dydo/blob/v{}/" + PAGE
TOOLS = "DynaDocs.Tests/coverage"


def quiet(call):
    out = io.StringIO()
    with contextlib.redirect_stdout(out):
        return call(), out.getvalue()


class PinsTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        repository = {"url": f"git+https://github.com/{OWNER}.git"}
        self.files = {
            "DynaDocs.csproj": "<Version>4.0.0</Version><InformationalVersion>4.0.0</InformationalVersion>"
                               f"<PackageReleaseNotes>{NOTES.format('4.0.0')}</PackageReleaseNotes>",
            "lint/Dydo.Analyzers/Dydo.Analyzers.csproj": "<Version>4.0.0</Version>",
            "npm/package.json": json.dumps({"version": "4.0.0", "repository": repository}),
            "lint/eslint-plugin-dydo/package.json": json.dumps({"version": "4.0.0", "repository": repository}),
            "Resources/Statechart/payload.json": json.dumps({"release": "4.0.0"}),
            "dydo.json": json.dumps({"dydoVersion": "4.0.0"}),
            PAGE: "# 4.0.0\n", OLD_PAGE: "# 3.6.0\n"}
        for path, text in self.files.items():
            (self.root / path).parent.mkdir(parents=True, exist_ok=True)
            (self.root / path).write_text(text, encoding="utf-8")

    def check(self, tag="v4.0.0"):
        return quiet(lambda: release_pins.main(["--repository", OWNER, *(["--tag", tag] if tag else [])], self.root))

    def test_a_tag_every_pin_matches_passes(self):
        """Job: contract: release.yml checklist step 1, a tag whose version every pin carries may publish."""
        self.assertEqual(0, self.check()[0])
        self.assertEqual(0, self.check(tag=None)[0])

    def test_each_pin_that_differs_stops_the_release(self):
        """Job: trap: DYD-3706, a pin left behind published a mixed release once any v* tag may publish."""
        cases = [("DynaDocs.csproj", "<Version>4.0.0", "<Version>3.6.0"),
                 ("DynaDocs.csproj", "<InformationalVersion>4.0.0", "<InformationalVersion>3.6.0"),
                 ("DynaDocs.csproj", "blob/v4.0.0", "blob/v3.6.0"),
                 ("DynaDocs.csproj", PAGE, "dydo/project/changelog/dydo-4-0-0-missing.md"),
                 ("DynaDocs.csproj", PAGE, OLD_PAGE),
                 ("DynaDocs.csproj", "<Version>4.0.0</Version>", ""),
                 ("lint/Dydo.Analyzers/Dydo.Analyzers.csproj", "4.0.0", "3.6.0"),
                 ("npm/package.json", '"4.0.0"', '"3.6.0"'),
                 ("npm/package.json", OWNER, "bodnarbalazs/dydo"),
                 ("lint/eslint-plugin-dydo/package.json", '"4.0.0"', '"3.6.0"'),
                 ("Resources/Statechart/payload.json", "4.0.0", "3.6.0"),
                 ("dydo.json", "4.0.0", "3.6.0"),
                 ("dydo.json", "dydoVersion", "other")]
        for path, old, new in cases:
            with self.subTest(path=path, new=new):
                self.assertIn(old, self.files[path])
                (self.root / path).write_text(self.files[path].replace(old, new), encoding="utf-8")
                for tag in ("v4.0.0", None):
                    code, output = self.check(tag)
                    self.assertEqual(1, code, output)
                self.assertIn("release notes page" if old == PAGE else path, output)
                (self.root / path).write_text(self.files[path], encoding="utf-8")

    def test_a_tag_no_pin_carries_stops_the_release(self):
        """Job: trap: DYD-3706, a stray v* tag."""
        for tag in ("v3.6.0", "v4.0.1", "v4.0.0-rc.1", "4.0.0", "vendor"):
            with self.subTest(tag=tag):
                self.assertEqual(1, self.check(tag)[0])


class StaticVerdictTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.git("init", "-q", "-b", "main")
        static = {"static": {"state": "configured"}}
        self.write(f"{TOOLS}/code_check.json", json.dumps({"stacks": [{"name": "node", "capabilities": static}]}))
        self.write("old.js", "1")
        self.commit("one")
        self.git("tag", "v1.0.0")
        self.write("new.js", "1")
        self.commit("two")

    def git(self, *args):
        config = ("-c", "user.name=t", "-c", "user.email=t@example.invalid", "-c", "commit.gpgsign=false")
        return subprocess.run(["git", "-C", str(self.root), *config, *args], check=True, capture_output=True,
                              text=True).stdout.strip()

    def write(self, path, text):
        (self.root / path).parent.mkdir(parents=True, exist_ok=True)
        (self.root / path).write_text(text, encoding="utf-8")

    def commit(self, message):
        self.git("add", "-A")
        self.git("commit", "-q", "-m", message)

    def judge(self, findings, commit=None, gaps=()):
        self.write(f"{release_static.RESULTS}/node-static.json", json.dumps({
            "candidate": {"commit": commit or self.git("rev-parse", "HEAD")}, "findings": findings, "gaps": list(gaps),
            "exitCode": 2 if gaps else int(bool(findings))}))
        return self.verdict()

    def verdict(self, *released):
        return quiet(lambda: release_static.main(["--released", *(released or ("v1.0.0",))], self.root))

    def test_only_a_finding_in_a_changed_file_fails(self):
        """Job: contract: DR 068 G5, at a release the static gates judge the changed files and report the rest."""
        old, new = {"gate": "cognitive", "path": "old.js"}, {"gate": "cognitive", "path": "new.js"}
        self.assertEqual(0, self.judge([])[0])
        code, output = self.judge([old])
        self.assertEqual(0, code)
        self.assertIn("Elsewhere, reported only: 1", output)
        self.assertEqual(1, self.judge([old, new])[0])
        self.assertEqual(1, self.judge([{"gate": "clone", "fragments": [{"path": "old.js"}, {"path": "new.js"}]}])[0])

    def test_a_type_error_fails_wherever_it_is(self):
        """Job: trap: DYD-3976, a change that broke the types of a file it did not touch was only reported, and
        no other CI step type-checks the statechart package."""
        error = {"gate": "typescript-build", "path": "old.js", "code": "TS2554"}
        code, output = self.judge([error, {"gate": "cognitive", "path": "old.js"}])
        self.assertEqual(1, code)
        self.assertIn("Failing: 1", output)
        self.assertIn("Elsewhere, reported only: 1", output)

    def test_what_nothing_measured_or_attributed_never_passes(self):
        """Job: trap: DYD-3706, the whole-tree run may fail, so its missing, stale or partial result must not pass."""
        self.assertEqual(1, self.judge([{"gate": "namespace-cycle", "members": ["A", "B"]}])[0])
        self.assertEqual(2, self.judge([], commit="0" * 40)[0])
        self.assertEqual(2, self.judge([], gaps=[{"message": "a collector failed"}])[0])
        (self.root / release_static.RESULTS / "node-static.json").unlink()
        self.assertEqual(2, self.verdict()[0])

    def test_a_run_of_one_stack_judges_only_that_stack(self):
        """Job: contract: DR 068 G5, a run of one stack judges that stack's changed files, never an unmeasured
        stack; a stack the manifest does not gate is refused, so a typo cannot pass."""
        static = {"static": {"state": "configured"}}
        self.write(f"{TOOLS}/code_check.json", json.dumps({"stacks": [
            {"name": "node", "capabilities": static}, {"name": "python", "capabilities": static}]}))
        self.commit("three")
        self.judge([{"gate": "cognitive", "path": "new.js"}])

        def one(since, stack):
            return quiet(lambda: release_static.main(["--since", since, "--stack", stack], self.root))[0]
        self.assertEqual(1, one("v1.0.0", "node"))
        self.assertEqual(0, one("HEAD^", "node"), "new.js did not change since")
        self.assertEqual(2, one("v1.0.0", "python"), "python was not measured")
        self.assertEqual(2, one("v1.0.0", "pyton"))

    def test_a_tag_whose_release_was_refused_is_never_the_baseline(self):
        """Job: trap: DYD-3777, a refused v* tag became the baseline, so what it was refused for passed next time."""
        finding = {"gate": "cognitive", "path": "new.js"}
        self.git("tag", "v1.1.0")
        self.write("later.js", "1")
        self.commit("three")
        self.git("tag", "v1.1.1")
        self.judge([finding])
        self.assertEqual(1, self.verdict("v1.0.0")[0], "v1.1.0 was refused")
        self.assertEqual(0, self.verdict("v1.1.0", "v1.0.0")[0], "v1.1.0 was published")
        self.assertEqual(1, self.verdict("v1.1.1", "v1.0.0")[0], "a rerun after v1.1.1 itself was published")
        self.assertEqual(2, self.verdict("v0.9.0")[0], "nothing published comes before")


class ReleaseWorkflowTests(unittest.TestCase):
    def test_nothing_publishes_before_every_gate_passed(self):
        """Job: contract: release.yml, release and nuget need the pins, CI, build, validation and package checks."""
        workflow = jobs(ROOT / ".github/workflows/release.yml")
        publishing = {name for name, job in workflow.items() if "write" in job["permissions"].values()}
        self.assertEqual({"release", "nuget"}, publishing)
        for name in publishing:
            with self.subTest(job=name):
                needs = {item.strip() for item in workflow[name]["needs"].strip("[]").split(",")}
                self.assertLessEqual({"pins", "ci", "build", "validation", "lint-packages"}, needs)
                # No status function: GitHub then skips the job unless everything it needs succeeded.
                self.assertEqual("${{ github.event_name == 'push' && startsWith(github.ref, 'refs/tags/v') }}",
                                 workflow[name]["if"])
        for name in ("pins", "ci", "validation"):
            self.assertNotIn("continue-on-error", workflow[name])
        reports = [step["name"] for step in workflow["validation"]["steps"] if "continue-on-error" in step]
        self.assertEqual(["Measure the static rules over the whole tree", "Report the full .NET suite on Windows"], reports)

    def test_a_pull_request_meets_the_static_gate_the_release_runs(self):
        """Job: trap: DYD-4390, pull request CI gated three of the five stacks by the pull request's own files, so a
        clone merged green that would have stopped the release."""
        release = jobs(ROOT / ".github/workflows/release.yml")["validation"]["steps"]
        path = ROOT / ".github/workflows/static-gate.yml"
        [gate] = jobs(path).values()
        self.assertIn("\n  pull_request:\n", path.read_text(encoding="utf-8"))
        self.assertNotIn("if", gate)
        measure, judge = [step for step in gate["steps"] if "static" in step.get("run", "") and "code_check" in step["run"]
                          or "release_static" in step.get("run", "")]
        for step, same in ((measure, "code_check.py gate static"), (judge, "release_static.py")):
            with self.subTest(step=step["name"]):
                [released] = [step["run"] for step in release if same in step.get("run", "")]
                self.assertEqual(released.replace("Scripts/python.exe", "bin/python"), step["run"])
                self.assertNotIn("if", step)
        self.assertNotIn("continue-on-error", judge)

    def test_the_stack_records_give_the_address_of_the_plugin_the_release_carries(self):
        """Job: contract: DYD-4214, a project installs eslint-plugin-dydo from the GitHub release at its dydo version."""
        package = json.loads((ROOT / "lint/eslint-plugin-dydo/package.json").read_text(encoding="utf-8"))["name"]
        address = f"https://github.com/{OWNER}/releases/download/v<dydo version>/{package}-<dydo version>.tgz"
        for folder in ("Scaffold/dydo/reference/stacks", "dydo/reference/stacks"):
            for page in ("typescript.md", "dotnet.md"):
                with self.subTest(page=f"{folder}/{page}"):
                    text = (ROOT / folder / page).read_text(encoding="utf-8")
                    # The version stays a placeholder, so no page can name another release than the project's.
                    self.assertEqual([address], re.findall(rf'"{package}": "([^"]*)"', text))
        workflow = jobs(ROOT / ".github/workflows/release.yml")
        upload = next(step["with"] for step in workflow["lint-packages"]["steps"] if step.get("name") == f"Upload {package}")
        self.assertTrue(upload["path"].endswith(f"/{package}-*.tgz"), upload["path"])
        self.assertEqual("error", upload["if-no-files-found"])
        steps = workflow["release"]["steps"]
        self.assertTrue(fnmatch.fnmatch(upload["name"], steps[0]["with"]["pattern"]), upload["name"])
        self.assertIn("sha256sum * > checksums.txt", steps[1]["run"])
        self.assertEqual("artifacts/*", steps[2]["with"]["files"])

    def test_the_release_archives_are_checked_before_anything_publishes(self):
        """Job: contract: DYD-4571, release and nuget wait for a job that checks all five archives for their notices."""
        job = jobs(ROOT / ".github/workflows/release.yml")["lint-packages"]
        self.assertIn("build", {item.strip() for item in job["needs"].strip("[]").split(",")})
        check = next(step["run"] for step in job["steps"] if "archives" in step.get("run", ""))
        self.assertIn("lint/check-packages.sh", check)
        self.assertIn("dydo-{linux-x64,linux-arm64,osx-x64,osx-arm64}.tar.gz", check)
        self.assertIn("dydo-win-x64.zip", check)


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


if __name__ == "__main__":
    unittest.main()
