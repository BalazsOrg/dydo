"""The POSIX owner of one verification subprocess: its session, process group and streams."""
from contextlib import ExitStack, contextmanager
import hashlib
import json
import os
from pathlib import Path
import selectors
import shutil
import signal
import subprocess
import sys
import time

ROOT = Path(__file__).resolve().parents[4]


def require(condition, message):
    if not condition:
        raise ValueError(message)


def write_json(path, value):
    """Write beside the file and then replace it: an interrupted write leaves what was there, not half a receipt."""
    part = path.with_name(path.name + ".part")
    part.write_text(json.dumps(value, indent=2) + "\n", encoding="utf-8")
    os.replace(part, path)


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


class Interrupts:
    """SIGINT, SIGTERM and SIGHUP: the first raises KeyboardInterrupt, or waits for the owner to read `requested` while
    it holds a child; later ones change nothing, so the cleanup that the first one starts runs to its end."""
    held = requested = False

    def catch(self):
        if os.name == "nt":
            return
        for number in (signal.SIGINT, signal.SIGTERM, signal.SIGHUP):
            if signal.getsignal(number) != signal.SIG_IGN:  # as under nohup
                # A caught signal is back to its default in a child, unlike an ignored or blocked one.
                signal.signal(number, self.receive)

    def receive(self, _number, _frame):
        first, self.requested = not self.requested, True
        if first and not self.held:
            raise KeyboardInterrupt

    @contextmanager
    def hold(self):
        self.held = True
        try:
            yield
        finally:
            self.held = False
        if self.requested:
            raise KeyboardInterrupt


interrupts = Interrupts()


def posix_members(pgid):
    """Keep the unreaped leader's PID reserved until its group has stopped."""
    if sys.platform == "darwin":
        snapshot = subprocess.run(["/bin/ps", "-axo", "pid=,pgid=,stat="],
                                  capture_output=True, text=True, check=True, timeout=1)
        rows = (line.split() for line in snapshot.stdout.splitlines())
        return {int(pid): state for pid, group, state in rows if int(group) == pgid}
    members = {}
    for path in Path("/proc").glob("[0-9]*/stat"):
        try:
            # comm can contain spaces and parentheses; the last ')' ends it.
            fields = path.read_text().rsplit(")", 1)[1].split()
        except (FileNotFoundError, ProcessLookupError):
            continue
        if int(fields[2]) == pgid:
            members[int(path.parent.name)] = fields[0]
    return members


def settled(result):
    """Refuse a receipt whose processes may still run. A driver that was killed left its last one unfinished: there
    the child's group tells."""
    if result.get("finished", True):
        require(result["cleanup_confirmed"], "Process cleanup unconfirmed; retain scratch and evidence")
        return
    running = [pid for pid, state in posix_members(result["root_identity"]["pgid"]).items() if not state.startswith("Z")]
    require(not running, f"A killed driver's child still runs, as {running}; end it, then clean up")


def posix_drain(selector, seconds):
    for key, _ in selector.select(max(0, min(seconds, 0.05))):
        data = os.read(key.fileobj.fileno(), 65536)
        if data:
            key.data.write(data)
        else:
            selector.unregister(key.fileobj)


def posix_observe(process, selector, result, deadline, interruptible=False):
    while True:
        if interruptible and interrupts.requested:
            raise KeyboardInterrupt
        members = posix_members(process.pid)
        result["members_observed"].update({str(pid): state for pid, state in members.items()})
        # Zombies cannot execute or hold streams. Adopted descendants are reaped by the OS,
        # not this owner; do not claim Windows Job accounting or descendant wait handles.
        result["group_quiescent"] = all(state.startswith("Z") for state in members.values())
        result["streams_complete"] = not selector.get_map()
        if result["group_quiescent"] and result["streams_complete"]:
            return
        remaining = deadline - time.monotonic()
        if remaining <= 0:
            raise subprocess.TimeoutExpired(process.args, 0)
        posix_drain(selector, remaining)


def posix_finish(process, selector, result):
    deadline = time.monotonic() + 10
    try:
        # The leader has deliberately not been waited/polled: even an exited root
        # pins the PGID, so teardown cannot signal a recycled unrelated group.
        try:
            os.killpg(process.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass
        posix_observe(process, selector, result, deadline)
    except (Exception, KeyboardInterrupt) as error:
        result["cleanup_error"] = f"{type(error).__name__}: {error}"
    finally:
        try:
            result["subject_status"] = process.wait(timeout=max(0, deadline - time.monotonic()))
            result["root_reaped"] = True
        except (Exception, KeyboardInterrupt) as error:
            result["cleanup_error"] = f"{type(error).__name__}: {error}"
    result["cleanup_confirmed"] = ("cleanup_error" not in result and result["root_reaped"]
                                   and result["group_quiescent"] and result["streams_complete"])


def posix_native(request, env, output, result):
    with ExitStack() as stack, interrupts.hold():
        selector = stack.enter_context(selectors.DefaultSelector())
        stdin = stack.enter_context((output / "stdin.txt").open("rb"))
        stdout = stack.enter_context((output / "stdout.log").open("wb", buffering=0))
        stderr = stack.enter_context((output / "stderr.log").open("wb", buffering=0))
        process = subprocess.Popen(request["argv"], cwd=request["cwd"], env=env,
                                   stdin=stdin, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
                                   start_new_session=True)
        try:
            result["cleanup_confirmed"] = False
            result["root_identity"] = {"pid": process.pid, "pgid": process.pid,
                                       "sid": process.pid, "executable": request["argv"][0]}
            write_json(output / "result.json", result)
            for stream, target in ((process.stdout, stdout), (process.stderr, stderr)):
                stack.callback(stream.close)
                selector.register(stream, selectors.EVENT_READ, target)
            posix_observe(process, selector, result, time.monotonic() + request["execution_seconds"],
                          interruptible=True)
        except subprocess.TimeoutExpired:
            result["failure_category"] = "timeout"
        except (Exception, KeyboardInterrupt) as error:
            result.update(failure_category=type(error).__name__, error=str(error))
        finally:
            posix_finish(process, selector, result)


def posix_owned(argv, *, cwd, env, input, output, timeout):
    require(signal.getsignal(signal.SIGCHLD) == signal.SIG_DFL,
            "POSIX owner requires default SIGCHLD handling to reserve its process group identity")
    executable = shutil.which(argv[0])
    if executable is None:
        raise FileNotFoundError(argv[0])
    output.mkdir()
    request = {"argv": [executable, *argv[1:]], "cwd": str(cwd),
               "execution_seconds": timeout, "teardown_seconds": 10}
    result = {"request": request, "runtime": {"platform": sys.platform, "python": sys.version,
               "executable": sys.executable}, "source": {"checkout": str(ROOT),
               "path": str(Path(__file__).resolve()), "sha256": digest(Path(__file__))},
              "containment": "POSIX session/process group",
              "containment_limits": "escaped sessions or process groups and abrupt owner death are not contained; "
                                    "zombie descendants await OS reaping; no Windows Job guarantees",
              # Confirmed until a process starts: with none there is nothing to clean up.
              "members_observed": {}, "cleanup_confirmed": True, "root_reaped": False, "finished": False,
              "group_quiescent": False, "streams_complete": False, "failure_category": None}
    try:
        (output / "stdin.txt").write_bytes(input.encode("utf-8"))
        posix_native(request, env, output, result)
    except (Exception, KeyboardInterrupt) as error:
        result.update(failure_category=type(error).__name__, error=str(error))
        raise
    finally:
        result["finished"] = True
        write_json(output / "result.json", result)
    stdout = (output / "stdout.log").read_bytes().decode("utf-8", errors="surrogateescape")
    stderr = (output / "stderr.log").read_bytes().decode("utf-8", errors="surrogateescape")
    if not result["cleanup_confirmed"]:
        raise RuntimeError("Owned process cleanup unconfirmed; retain scratch and inspect evidence")
    if result["failure_category"] == "timeout":
        raise subprocess.TimeoutExpired(argv, timeout, output=stdout, stderr=stderr)
    if result["failure_category"]:
        raise RuntimeError(f"Owned process observation failed: {result['failure_category']}")
    return subprocess.CompletedProcess(argv, result["subject_status"], stdout, stderr)
