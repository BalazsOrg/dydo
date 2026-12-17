"""A throwaway repository holding a copy of the testing facade, driven at its command line.

The facade, `gap_check.py`, is copied beside a manifest the case writes, into a fresh Git
repository under the temp folder, so the repository it discovers is that one. It runs in a child
interpreter with an environment built from nothing: a scratch HOME and TMPDIR, and a PATH holding
only the case's own bin folder. Nothing of the developer's shell, Git or proxy settings reaches it.

The one input no fixture can supply from outside is the kernel's: the facade reads its cgroup from
`/proc/self/cgroup` and `/sys/fs/cgroup`. A bootstrap points those two at fixture files before it
calls the facade's own `main`; by default they do not exist, so no host cgroup decides a row.
"""
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import time

COVERAGE = Path(__file__).resolve().parents[1]
FACADE = COVERAGE / "gap_check.py"

# Runs the copied facade's own main(). argv: folder, cgroup root, self-cgroup file, clock factor,
# then the facade's arguments. A clock factor above 1 makes the facade's monotonic clock run that
# many times faster than the real one, so a 1830-second deadline passes in seconds.
BOOTSTRAP = """import signal, sys, time, types
from pathlib import Path
signal.signal(signal.SIGINT, signal.default_int_handler)
folder, cgroup_root, self_cgroup, factor = sys.argv[1:5]
del sys.argv[1:5]
sys.path.insert(0, folder)
import gap_check
gap_check.CGROUP_ROOT, gap_check.SELF_CGROUP = Path(cgroup_root), Path(self_cgroup)
if float(factor) != 1:
    base = time.monotonic()
    clock = types.SimpleNamespace(**vars(time))
    clock.monotonic = lambda: base + (time.monotonic() - base) * float(factor)
    gap_check.time = clock
sys.exit(gap_check.main())
"""

# A stand-in adapter. It records what it saw to $CHILD_LOG (one JSON line per launch), may write
# files, and then behaves as $CHILD_<label>_MODE says: exit N, sleep N then exit 0, hang ignoring SIGINT, or hang until
# SIGINT and then clean up. The label is its first argument.
CHILD = """import json, os, signal, sys, time
from pathlib import Path
label, *rest = sys.argv[1:]
mode = os.environ.get("CHILD_" + label.upper() + "_MODE", "exit:0")
seen = {"label": label, "argv": rest, "cwd": os.getcwd(), "pid": os.getpid(),
        "remaining": float(os.environ["DYDO_ROW_DEADLINE"]) - time.monotonic() if "DYDO_ROW_DEADLINE" in os.environ else None,
        "env": {key: os.environ.get(key) for key in ("PYTHON", "DYDO_ROW_DEADLINE", "MSBUILDDISABLENODEREUSE",
                "DOTNET_CLI_USE_MSBUILD_SERVER", "UseSharedCompilation", "PROBE")}}
with open(os.environ["CHILD_LOG"], "a", encoding="utf-8") as log:
    log.write(json.dumps(seen) + "\\n")
for item in os.environ.get("CHILD_" + label.upper() + "_WRITE", "").split("\\n"):
    if item:
        path, _, text = item.partition("=")
        Path(path).parent.mkdir(parents=True, exist_ok=True)
        Path(path).write_text(text or str(time.time_ns()), encoding="utf-8")
oom = os.environ.get("CHILD_" + label.upper() + "_OOM")
if oom:
    Path(oom).write_text("oom 1\\noom_kill 1\\n", encoding="ascii")
kind, _, value = mode.partition(":")
if kind == "exit":
    sys.exit(int(value))
if kind == "sleep":
    time.sleep(float(value))
    sys.exit(0)
marker = Path(os.environ["CHILD_LOG"]).with_name(label + ".cleaned")
if kind == "ignore":
    signal.signal(signal.SIGINT, signal.SIG_IGN)
    Path(os.environ["CHILD_LOG"]).with_name(label + ".started").write_text("x")
    while True:
        time.sleep(0.05)
try:
    Path(os.environ["CHILD_LOG"]).with_name(label + ".started").write_text("x")
    while True:
        time.sleep(0.05)
except KeyboardInterrupt:
    time.sleep(float(value or 0))
    marker.write_text("cleaned")
    sys.exit(3)
"""


def fixture_parent():
    """The temp folder's real path. A PATH entry is the fixture's own bin folder, so a temp folder
    holding the path separator would split it; setup refuses that instead of running elsewhere."""
    parent = Path(tempfile.gettempdir()).resolve()
    if os.pathsep in str(parent):
        raise RuntimeError(f"the temp folder {parent} holds {os.pathsep!r}; run the tests with a TMPDIR without it")
    if parent.parent == parent:
        raise RuntimeError(f"the temp folder resolves to the filesystem root {parent}; run the tests with a TMPDIR that is a real folder")
    return parent


def clean_environment(scratch, bin_folder, **extra):
    """Only what the case sets: no inherited shell, Git, XDG, proxy or DYDO_ variable."""
    environment = {"PATH": str(bin_folder), "HOME": str(scratch / "home"), "TMPDIR": str(scratch / "tmp"),
                   "LANG": "C.UTF-8", "GIT_CONFIG_NOSYSTEM": "1", "SHELL": "dydo-test-no-shell",
                   "PYTHONDONTWRITEBYTECODE": "1"}
    if os.name == "nt":
        environment["SYSTEMROOT"] = os.environ.get("SYSTEMROOT", r"C:\Windows")
    environment.update(extra)
    return environment


def git(repo, *arguments, environment):
    subprocess.run(["git", "-C", str(repo), "-c", "user.name=t", "-c", "user.email=t@example.invalid",
                    "-c", "commit.gpgsign=false", "-c", "core.hooksPath=/dev/null", *arguments],
                   check=True, capture_output=True, env=environment)


class FacadeRepository:
    """One case's repository. `stack()` builds manifest stacks whose rows run the stand-in child."""

    def __init__(self, case):
        if os.name == "nt":
            case.skipTest("the fixture's stand-ins are POSIX scripts; Windows is not tested (Balazs, 16 Dec)")
        scope =tempfile.TemporaryDirectory(prefix="dydo-facade-test-", dir=fixture_parent())
        case.addCleanup(scope.cleanup)
        self.scratch = Path(scope.name)
        self.repo, self.bin = self.scratch / "repo", self.scratch / "bin"
        for folder in (self.repo / "tools", self.bin, self.scratch / "home", self.scratch / "tmp", self.scratch / "cgroup"):
            folder.mkdir(parents=True)
        os.symlink(shutil.which("git"), self.bin / ("git.exe" if os.name == "nt" else "git"))
        shutil.copy2(FACADE, self.repo / "tools/gap_check.py")
        (self.repo / "tools/child.py").write_text(CHILD, encoding="utf-8")
        self.log = self.scratch / "child.log"
        self.environment = clean_environment(self.scratch, self.bin, CHILD_LOG=str(self.log))
        git(self.repo, "init", "--quiet", environment=self.environment)
        self.self_cgroup = self.scratch / "cgroup/absent"
        self.cgroup_root = self.scratch / "cgroup"
        self.manifest({"schema": 1, "artifactRoot": "results", "stacks": [self.stack("one")]})

    @staticmethod
    def stack(name, cwd=".", isolation=None, **capabilities):
        """A stack whose every capability runs the child labelled `<name>-<capability>`, unless given."""
        rows = {}
        for capability in ("test", "static", "coverage", "mutation"):
            if capability in capabilities:
                rows[capability] = capabilities[capability]
            elif capability == "mutation":
                rows[capability] = {"state": "unavailable", "reason": "no mutation tool here"}
            else:
                rows[capability] = FacadeRepository.row(f"{name}-{capability}", capability != "test")
        return {"name": name, "kind": "fixture", "cwd": cwd,
                "isolation": isolation or {"requirement": "in-place", "evidence": {"state": "verified", "kind": "direct"}},
                "capabilities": rows}

    @staticmethod
    def row(label, artifact=True, extra=()):
        artifacts = [{"path": f"results/adapters/{label}.json", "required": True}] if artifact else []
        return {"state": "configured", "command": {"kind": "current-python", "argv": ["tools/child.py", label, *extra]},
                "artifacts": artifacts}

    def manifest(self, value):
        (self.repo / "tools/gap_check.json").write_text(json.dumps(value), encoding="utf-8")

    def refresh(self, label):
        """The child for `label` writes its declared artifact, as a successful adapter does."""
        self.environment[f"CHILD_{label.upper()}_WRITE"] = str(self.repo / f"results/adapters/{label}.json")

    def refresh_all(self, *names):
        for name in names:
            for capability in ("static", "coverage"):
                self.refresh(f"{name}-{capability}")

    def mode(self, label, mode):
        self.environment[f"CHILD_{label.upper()}_MODE"] = mode

    def run(self, *arguments, factor=1, timeout=120, wait=True):
        command = [sys.executable, "-c", BOOTSTRAP, str(self.repo / "tools"), str(self.cgroup_root),
                   str(self.self_cgroup), str(factor), *arguments]
        process = subprocess.Popen(command, cwd=self.repo, env=self.environment, stdout=subprocess.PIPE,
                                   stderr=subprocess.PIPE, text=True, encoding="utf-8")
        if not wait:
            return process
        return self.finish(process, timeout)

    def finish(self, process, timeout=120):
        """The outcome; a facade still running at the timeout is killed, so no case leaks it."""
        try:
            stdout, stderr = process.communicate(timeout=timeout)
        except subprocess.TimeoutExpired:
            process.kill()
            process.communicate()
            raise
        return Outcome(process.returncode, stdout, stderr, self)

    def await_file(self, path, seconds=30):
        deadline = time.monotonic() + seconds
        while not path.exists():
            if time.monotonic() > deadline:
                raise AssertionError(f"{path} never appeared")
            time.sleep(0.05)

    def launches(self):
        if not self.log.exists():
            return []
        return [json.loads(line) for line in self.log.read_text(encoding="utf-8").splitlines()]

    def results(self):
        return sorted((self.repo / "results").glob("run-*/result.json"))


class Outcome:
    def __init__(self, code, stdout, stderr, repository):
        self.code, self.stdout, self.stderr, self.repository = code, stdout, stderr, repository

    def __str__(self):
        return f"exit {self.code}\nstdout:\n{self.stdout}\nstderr:\n{self.stderr}"

    @property
    def result(self):
        """The one result.json this run printed the path of."""
        line = next(line for line in self.stdout.splitlines() if line.startswith("Result: "))
        return json.loads(Path(line[len("Result: "):]).read_text(encoding="utf-8"))

    def rows(self):
        return [(row["stack"], row["capability"], row["state"], row["resultExit"]) for row in self.result["results"]]
