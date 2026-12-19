"""A throwaway repository holding a copy of the testing facade, driven at its command line.

The facade, `gap_check.py`, is copied beside a manifest the case writes, into a fresh Git
repository under the temp folder, so the repository it discovers is that one. It runs in a child
interpreter with an environment built from nothing: a scratch HOME and TMPDIR, and a PATH holding
only the case's own bin folder. Nothing of the developer's shell, Git or proxy settings reaches it.

The one input no fixture can supply from outside is the kernel's: the facade reads its cgroup from
`/proc/self/cgroup` and `/sys/fs/cgroup`. A bootstrap points those two at fixture files before it
calls the facade's own `main`; by default they do not exist, so no host cgroup decides a row.

The facade runs in a session of its own. Its single-threaded launchers pass a shared lock to
each child, which must register before exec. Teardown takes the same lock exclusively.
"""
from contextlib import ExitStack, contextmanager
import json
import os
from pathlib import Path
import selectors
import shutil
import signal
import subprocess
import sys
import tempfile
import time
import unittest

COVERAGE = Path(__file__).resolve().parents[1]
FACADE = COVERAGE / "gap_check.py"

TRACK_LAUNCHES = """import fcntl, os, signal, subprocess
signal.alarm(180)

class RegisteredProcess(subprocess.Popen):
    def __init__(self, *args, **kwargs):
        registry = os.open(os.environ["CHILD_REGISTRY"], os.O_RDONLY | os.O_DIRECTORY)
        try:
            fcntl.flock(registry, fcntl.LOCK_SH)

            def register():
                os.set_inheritable(registry, False)
                marker = os.open(str(os.getpid()), os.O_CREAT | os.O_WRONLY | os.O_NOFOLLOW, 0o600, dir_fd=registry)
                os.close(marker)

            super().__init__(*args, pass_fds=(registry,), preexec_fn=register, **kwargs)
        finally:
            os.close(registry)

subprocess.Popen = RegisteredProcess
"""

# Runs the copied facade's own main(). argv: folder, cgroup root, self-cgroup file, clock factor,
# then the facade's arguments. A clock factor above 1 makes the facade's monotonic clock run that
# many times faster than the real one, so a 1830-second deadline passes in seconds.
BOOTSTRAP = TRACK_LAUNCHES + """import signal, sys, time, types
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

# A second member of a stand-in's process group: it records its pid, then waits. On SIGINT it
# writes its marker and exits, unless it was told to ignore the interrupt.
MEMBER = """import signal, sys, time
from pathlib import Path
signal.alarm(180)
pid_file, marker, ignore = sys.argv[1:4]
if ignore == "1":
    signal.signal(signal.SIGINT, signal.SIG_IGN)
pending = Path(pid_file).with_suffix(".pending")
pending.write_text(str(__import__("os").getpid()))
pending.replace(pid_file)
try:
    while True:
        time.sleep(0.05)
except KeyboardInterrupt:
    Path(marker).write_text("cleaned")
"""

# A stand-in adapter. It logs what it saw to $CHILD_LOG as one JSON line, starting the monotonic
# time, then carries out $CHILD_<label>_ACTIONS: a JSON list of file actions, each refused unless its
# path lies inside $CHILD_SCRATCH. Then it behaves as $CHILD_<label>_MODE says: exit N, sleep N then
# exit 0, hang ignoring SIGINT, or hang until SIGINT and clean up for N seconds. With
# $CHILD_<label>_MEMBER set it first starts a second member of its process group. Before it exits
# on its own it logs an end time.
CHILD = TRACK_LAUNCHES + """import json, os, signal, subprocess, sys, time
from pathlib import Path
start = time.monotonic()
label, *rest = sys.argv[1:]
prefix = "CHILD_" + label.upper() + "_"
mode = os.environ.get(prefix + "MODE", "exit:0")
log_path = Path(os.environ["CHILD_LOG"])
scratch = Path(os.environ["CHILD_SCRATCH"]).resolve()
seen = {"label": label, "argv": rest, "cwd": os.getcwd(), "pid": os.getpid(), "start": start,
        "deadline": float(os.environ["DYDO_ROW_DEADLINE"]) if "DYDO_ROW_DEADLINE" in os.environ else None,
        "env": {key: os.environ.get(key) for key in ("PYTHON", "DYDO_ROW_DEADLINE", "MSBUILDDISABLENODEREUSE",
                "DOTNET_CLI_USE_MSBUILD_SERVER", "UseSharedCompilation", "PROBE")}}
seen["remaining"] = seen["deadline"] - start if seen["deadline"] is not None else None

def log(record):
    with open(log_path, "a", encoding="utf-8") as stream:
        stream.write(json.dumps(record) + "\\n")

log(seen)
for action in json.loads(os.environ.get(prefix + "ACTIONS", "[]")):
    path = Path(action["path"])
    if not path.resolve().is_relative_to(scratch):
        sys.exit(f"stand-in {label}: refusing to touch {path!r} outside the case's scratch folder")
    if action.get("touch"):
        os.utime(path)
        continue
    before = path.stat() if path.exists() else None
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(action["text"] if action.get("text") is not None else str(time.time_ns()), encoding="utf-8")
    if action.get("keep_times") and before is not None:
        os.utime(path, ns=(before.st_atime_ns, before.st_mtime_ns))
oom = os.environ.get(prefix + "OOM")
if oom:
    Path(oom).write_text("oom 1\\noom_kill 1\\n", encoding="ascii")
kind, _, value = mode.partition(":")
folder = log_path.parent
if os.environ.get(prefix + "MEMBER"):
    subprocess.Popen([sys.executable, "-c", os.environ["CHILD_MEMBER_CODE"], str(folder / (label + ".member.pid")),
                      str(folder / (label + ".member.cleaned")), "1" if kind == "ignore" else "0"],
                     stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    while not (folder / (label + ".member.pid")).exists():
        time.sleep(0.02)
if kind in ("exit", "sleep"):
    if kind == "sleep":
        time.sleep(float(value))
    log({"label": label, "event": "end", "end": time.monotonic()})
    sys.exit(int(value) if kind == "exit" else 0)
if kind == "ignore":
    signal.signal(signal.SIGINT, signal.SIG_IGN)
    (folder / (label + ".started")).write_text("x")
    while True:
        time.sleep(0.05)
try:
    (folder / (label + ".started")).write_text("x")
    while True:
        time.sleep(0.05)
except KeyboardInterrupt:
    time.sleep(float(value or 0))
    (folder / (label + ".cleaned")).write_text("cleaned")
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


def alive(pid):
    """Running, and not a zombie its parent has yet to reap."""
    try:
        os.kill(pid, 0)
    except (ProcessLookupError, PermissionError):
        return False
    status = Path(f"/proc/{pid}/stat")
    try:
        return not status.read_text().split(") ")[-1].startswith("Z")
    except OSError:
        return False


@contextmanager
def ownership_checks(owns):
    unreadable = {}

    def verified(pid):
        try:
            return owns(pid)
        except OSError as error:
            unreadable[pid] = error.errno
            return False

    try:
        yield verified
    except Exception as error:
        if unreadable:
            error.add_note(f"Unverified ownership (pid to errno): {unreadable}")
        raise
    if unreadable:
        raise OSError(f"Unverified ownership (pid to errno): {unreadable}")


class FacadeRepository:
    """One case's repository. `stack()` builds manifest stacks whose rows run the stand-in child."""

    def __init__(self, case, parent=None):
        if os.name == "nt":
            case.skipTest("the fixture's stand-ins are POSIX scripts; Windows is not tested (Balazs, 16 Dec)")
        scope = tempfile.TemporaryDirectory(prefix="dydo-facade-test-", dir=parent or fixture_parent())
        case.addCleanup(scope.cleanup)
        self.processes = []
        self._launch_attempted = False
        self.scratch = Path(scope.name)
        self.repo, self.bin = self.scratch / "repo", self.scratch / "bin"
        for folder in (self.repo / "tools", self.bin, self.scratch / "home", self.scratch / "tmp", self.scratch / "cgroup"):
            folder.mkdir(parents=True)
        os.symlink(shutil.which("git"), self.bin / "git")
        shutil.copy2(FACADE, self.repo / "tools/gap_check.py")
        (self.repo / "tools/child.py").write_text(CHILD, encoding="utf-8")
        self.log = self.scratch / "child.log"
        self.registry = self.scratch / "children"
        self.registry.mkdir()
        case.addCleanup(self.end_owned)
        self.environment = clean_environment(self.scratch, self.bin, CHILD_LOG=str(self.log),
                                             CHILD_SCRATCH=str(self.scratch), CHILD_MEMBER_CODE=MEMBER,
                                             CHILD_REGISTRY=str(self.registry))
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

    def actions(self, label, *actions):
        """The file actions the child for `label` carries out: dicts of path and text, keep_times or touch."""
        self.environment[f"CHILD_{label.upper()}_ACTIONS"] = json.dumps(
            [{**action, "path": str(action["path"])} for action in actions])

    def refresh(self, label):
        """The child for `label` writes its declared artifact, as a successful adapter does."""
        self.actions(label, {"path": self.repo / f"results/adapters/{label}.json"})

    def refresh_all(self, *names):
        for name in names:
            for capability in ("static", "coverage"):
                self.refresh(f"{name}-{capability}")

    def mode(self, label, mode):
        self.environment[f"CHILD_{label.upper()}_MODE"] = mode

    def run(self, *arguments, factor=1, timeout=120, wait=True, folder=None):
        """Run the facade copy in `folder` (the repository's `tools`, by default)."""
        if sys.platform != "linux":
            raise unittest.SkipTest("facade launches require Linux pidfds and /proc for safe cleanup")
        with ExitStack() as handles, selectors.DefaultSelector() as exits:
            handle = os.pidfd_open(os.getpid())
            handles.callback(os.close, handle)
            signal.pidfd_send_signal(handle, 0)
            exits.register(handle, selectors.EVENT_READ)
            if exits.select(0):
                raise RuntimeError("pidfd reported the test runner itself as exited")
        try:
            with Path(f"/proc/{os.getpid()}/environ").open("rb", buffering=0) as source:
                source.read(1)
        except OSError as error:
            raise OSError(error.errno, "cannot read process ownership markers") from None

        command = [sys.executable, "-c", BOOTSTRAP, str(folder or self.repo / "tools"), str(self.cgroup_root),
                   str(self.self_cgroup), str(factor), *arguments]
        self._launch_attempted = True
        process = subprocess.Popen(command, cwd=self.repo, env=self.environment, stdout=subprocess.PIPE,
                                   stderr=subprocess.PIPE, text=True, encoding="utf-8", start_new_session=True)
        self.processes.append(process)
        if not wait:
            return process
        return self.finish(process, timeout)

    def finish(self, process, timeout=120):
        """The outcome. A facade still running at the timeout is ended with everything it started,
        and the case fails on the timeout."""
        try:
            stdout, stderr = process.communicate(timeout=timeout)
        except subprocess.TimeoutExpired:
            self.end_owned()
            raise
        return Outcome(process.returncode, stdout, stderr, self)

    @staticmethod
    def _stop_launches(registry, deadline):
        import fcntl
        while True:
            try:
                fcntl.flock(registry, fcntl.LOCK_EX | fcntl.LOCK_NB)
                return
            except BlockingIOError:
                remaining = deadline - time.monotonic()
                if remaining <= 0:
                    raise TimeoutError("a child launch did not finish registering") from None
                time.sleep(min(0.01, remaining))

    def owns(self, pid):
        """Only the inherited scratch marker identifies stand-ins launched with relative paths."""
        marker = b"\0CHILD_SCRATCH=" + str(self.scratch).encode() + b"\0"
        try:
            return marker in b"\0" + Path(f"/proc/{pid}/environ").read_bytes()
        except (FileNotFoundError, ProcessLookupError):
            return False
        except OSError as error:
            raise OSError(error.errno, f"cannot verify ownership of {pid}") from None

    @staticmethod
    def _pin_owned(pids, handles, exits, verified):
        """Check ownership again after opening the pidfd in case the pid was reused."""
        for pid in pids:
            if not verified(pid):
                continue
            try:
                handle = os.pidfd_open(pid)
            except ProcessLookupError:
                continue
            handles.callback(os.close, handle)
            if verified(pid):
                exits.register(handle, selectors.EVENT_READ, pid)

    def end_owned(self):
        """Signal only the verified handles. Pipe EOF alone cannot confirm their exit."""
        deadline = time.monotonic() + 10
        with ownership_checks(self.owns) as verified, ExitStack() as handles, ExitStack() as monitoring:
            exits = None
            if self._launch_attempted or self.processes:
                exits = monitoring.enter_context(selectors.DefaultSelector())
                self._pin_owned((process.pid for process in self.processes), handles, exits, verified)
            registry = os.open(self.registry, os.O_RDONLY | os.O_DIRECTORY)
            handles.callback(os.close, registry)
            self._stop_launches(registry, deadline)
            registered = os.listdir(registry)
            if exits is None:
                if not registered:
                    return
                exits = monitoring.enter_context(selectors.DefaultSelector())
            self._pin_owned(map(int, registered), handles, exits, verified)
            for key in exits.get_map().values():
                try:
                    signal.pidfd_send_signal(key.fd, signal.SIGKILL)
                except ProcessLookupError:
                    pass

            for process in self.processes:
                if process.returncode is None or not process.stdout.closed:
                    process.communicate(timeout=max(0, deadline - time.monotonic()))
            while exits.get_map():
                ready = exits.select(max(0, deadline - time.monotonic()))
                if not ready:
                    pending = [key.data for key in exits.get_map().values()]
                    raise TimeoutError(f"teardown could not confirm exit of {pending}")
                for key, _ in ready:
                    exits.unregister(key.fd)

    def await_file(self, path, seconds=30):
        deadline = time.monotonic() + seconds
        while not path.exists():
            if time.monotonic() > deadline:
                raise AssertionError(f"{path} never appeared")
            time.sleep(0.05)

    def records(self):
        if not self.log.exists():
            return []
        return [json.loads(line) for line in self.log.read_text(encoding="utf-8").splitlines()]

    def launches(self):
        return [record for record in self.records() if "event" not in record]

    def ends(self):
        return {record["label"]: record["end"] for record in self.records() if record.get("event") == "end"}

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
