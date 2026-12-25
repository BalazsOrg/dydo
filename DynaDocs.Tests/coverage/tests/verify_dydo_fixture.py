"""verify-dydo's driver in a throwaway Git repository, for the test classes that drive its command line.

The driver and its helpers are copied into the repository at their own relative paths, so the
checkout it owns is that repository, and its runs live under the case's own TMPDIR."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys

from facade_fixture import COVERAGE, FacadeRepository, git

SCRIPTS = COVERAGE.parents[1] / "skills/engineering/verify-dydo/scripts"
DRIVER = "skills/engineering/verify-dydo/scripts/control_dydo.py"


class DriverCheckout:
    """`setUp` for a unittest case: the checkout, its environment, and one run as `launch` allocates it."""

    def setUp(self):
        self.fixture = FacadeRepository(self)
        self.repo, self.env = self.fixture.scratch / "checkout", self.fixture.environment
        scripts = self.repo / "skills/engineering/verify-dydo/scripts"
        scripts.mkdir(parents=True)
        for path in SCRIPTS.glob("*.py"):
            if path.name != "officer_transition.py":
                shutil.copy2(path, scripts / path.name)
        (self.repo / "DynaDocs.Tests/coverage").mkdir(parents=True)
        shutil.copy2(COVERAGE / "windows_job.py", self.repo / "DynaDocs.Tests/coverage/windows_job.py")
        git(self.repo, "init", "--quiet", environment=self.env)
        git(self.repo, "add", ".", environment=self.env)
        git(self.repo, "commit", "--quiet", "-m", "fixture", environment=self.env)
        self.runs = Path(self.env["TMPDIR"]) / f"dydo-verification-{os.getuid()}"
        self.runs.mkdir(mode=0o700)
        self.run_path = self.allocate("0" * 32)

    def allocate(self, name, checkout=None, parent=None):
        """A run as `launch` allocates it: owner, starting state, evidence and a scratch project."""
        run = (parent or self.runs) / name
        (run / "scratch/project").mkdir(parents=True)
        (run / "evidence").mkdir()
        (run / "scratch/project/file.txt").write_text("scratch")
        (run / "evidence/candidate.json").write_text("{}")
        owner = {"schema": 1, "run": str(run), "checkout": str(checkout or self.repo)}
        (run / "owner.json").write_text(json.dumps(owner))
        (run / "state.json").write_text(json.dumps({"phase": "starting"}))
        return run

    def fresh_run(self):
        """A fresh run in place of the last one, so each subcase starts from launch's layout."""
        shutil.rmtree(self.run_path)
        self.run_path = self.allocate("0" * 32)

    def command(self, verb, run=None):
        return [sys.executable, str(self.repo / DRIVER), verb, *(["--run", str(run)] if run else [])]

    def driver(self, verb, run=None, **extra):
        return subprocess.run(self.command(verb, run), cwd=self.repo, env={**self.env, **extra},
                              capture_output=True, text=True, timeout=120)

    def ready(self, candidate=None, hook="dydo guard --host claude"):
        """A launched run that passes every Doctor check: the candidate as committed, a built
        `dydo.dll` whose hash state records, the mock Git folder, the hook init installs and the
        generated files' hashes. The `dotnet` on the case's PATH is a stand-in that prints a version
        and exits with $STANDIN_DOTNET_EXIT."""
        project = self.run_path / "scratch/project"
        (project / ".git").mkdir()
        (project / ".claude").mkdir()
        (project / ".claude/settings.json").write_text(json.dumps(
            {"hooks": {"PreToolUse": [{"hooks": [{"command": hook}]}]}}))
        fixture = {}
        for name in ("dydo.json", "dydo/index.md", "AGENTS.md", "dydo/files-off-limits.md", ".claude/settings.json"):
            (project / name).parent.mkdir(parents=True, exist_ok=True)
            if not (project / name).exists():
                (project / name).write_text("fixture")
            fixture[name] = hashlib.sha256((project / name).read_bytes()).hexdigest()
        (self.run_path / "scratch/bin").mkdir()
        (self.run_path / "scratch/bin/dydo.dll").write_bytes(b"built candidate")
        build = {"dydo.dll": hashlib.sha256(b"built candidate").hexdigest()}
        (self.run_path / "state.json").write_text(json.dumps(
            {"phase": "ready", "candidate": candidate or self.current_candidate(), "build": build, "fixture": fixture}))
        self.dotnet("import os, sys\nprint('4.0.0-standin')\nsys.exit(int(os.environ.get('STANDIN_DOTNET_EXIT', '0')))\n")

    def dotnet(self, code):
        """Put a stand-in for dotnet, the Python `code`, on the case's PATH."""
        path = self.fixture.bin / "dotnet"
        path.write_text(f"#!{sys.executable}\n{code}")
        path.chmod(0o755)

    def current_candidate(self):
        head = subprocess.run(["git", "-C", str(self.repo), "rev-parse", "HEAD"], env=self.env, check=True,
                              capture_output=True, text=True).stdout
        return {"head": head.strip(), "diff_sha256": hashlib.sha256(b"").hexdigest(), "untracked": {}}

    def receipts(self, program):
        """The receipts of the children that ran `program`."""
        rows = [json.loads(path.read_text()) for path in (self.run_path / "evidence").glob("*.json")]
        return [row for row in rows if row.get("argv", [""])[0] == program]
