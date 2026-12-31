"""One row's run: its child process, deadline, interrupts and artifacts, and the suite verdict drawn from coverage."""
from contextlib import contextmanager
import hashlib
import json
import os
import signal
import subprocess
import sys
import time

from code_check_manifest import ContractError, contained, prepare_row, resolve_executable, result

EXECUTION_SECONDS_MAXIMUM = 1800
# DYD-1157: hosted Windows Python coverage passed at 1783 s and repeatedly exhausted 1800 s.
WINDOWS_PYTHON_COVERAGE_SECONDS = 2700
CLEANUP_SECONDS = 30
REAP_SECONDS = 1
ROW_DEADLINE_ENV = "DYDO_ROW_DEADLINE"


interrupted = False
interrupt_deferred = False
interrupt_handlers = {}
completed_publication = None


def interrupt(signum, frame):
    """Honor the caller's handler, but own its KeyboardInterrupt through cleanup and handoff.

    A completed run retains publication ownership: the return opcode can already have loaded
    an exit code, so a late signal must publish and exit here rather than return that stale code.
    Further interrupts cannot abort cleanup or publication.
    """
    global interrupted
    if interrupted:
        return
    try:
        interrupt_handlers.get(signum, signal.default_int_handler)(signum, frame)
    except KeyboardInterrupt:
        interrupted = True
    else:
        return
    if completed_publication is not None:
        try:
            completed_publication()
        except (ContractError, OSError) as error:
            print(f"Invalid request or artifact destination: {error}", file=sys.stderr)
        raise SystemExit(130)
    if not interrupt_deferred:
        raise KeyboardInterrupt


def install_interrupt_handlers():
    for signum in (signal.SIGINT, *([signal.SIGBREAK] if sys.platform == "win32" else [])):
        handler = signal.getsignal(signum)
        if handler in (signal.SIG_IGN, interrupt):
            continue
        interrupt_handlers[signum] = handler if callable(handler) else signal.default_int_handler
        signal.signal(signum, interrupt)


@contextmanager
def defer_interrupt(deferred=True):
    """Record signals without unwinding ownership changes; never change the child's signal mask.

    The caller checks `interrupted` at its next safe boundary. Waiting for an owned child opts
    back into delivery so cancellation can stop it promptly.
    """
    global interrupt_deferred
    previous = interrupt_deferred
    interrupt_deferred = deferred
    try:
        yield
    finally:
        interrupt_deferred = previous


def artifact_snapshot(root, value):
    path = contained(root, value)
    if path is None:
        raise ContractError(f"artifact escapes repository: {value}")
    if not path.exists():
        return None
    entries = [path, *sorted(path.rglob("*"))] if path.is_dir() else [path]
    snapshot = []
    for entry in entries:
        if not entry.resolve().is_relative_to(root):
            raise ContractError(f"artifact entry escapes repository: {entry}")
        info = entry.stat()
        digest = None
        if entry.is_file():
            hasher = hashlib.sha256()
            with entry.open("rb") as stream:
                for chunk in iter(lambda: stream.read(65536), b""):
                    hasher.update(chunk)
            digest = hasher.digest()
        elif not entry.is_dir():
            raise ContractError(f"artifact is not a file or directory: {entry}")
        snapshot.append((str(entry.relative_to(path)), info.st_mode, info.st_ino, info.st_size, info.st_mtime_ns, digest))
    return snapshot


def held(call, *args):
    """Make one Popen call with SIGINT held. An interrupt raised inside POSIX Popen after it takes
    its waitpid lock leaks the lock, and the facade can then never reap an exited adapter. Held, the
    interrupt surfaces here once the call returns. Windows Popen reaps by handle and takes no lock.
    The mask is the calling thread's: this holds only while the facade's main thread is the one
    thread a process-directed SIGINT can reach, so the facade must start no thread that leaves it
    unblocked."""
    if not hasattr(signal, "pthread_sigmask") or signal.SIGINT in signal.pthread_sigmask(signal.SIG_BLOCK, ()):
        return call(*args)
    try:
        signal.pthread_sigmask(signal.SIG_BLOCK, (signal.SIGINT,))
        return call(*args)
    finally:
        signal.pthread_sigmask(signal.SIG_UNBLOCK, (signal.SIGINT,))


def exit_confirmed(child, deadline):
    """Wait in short held slices, so an interrupt surfaces between them, never inside the reap."""
    while held(child.poll) is None:
        if time.monotonic() >= deadline:
            return False
        try:
            held(child.wait, min(0.2, max(0, deadline - time.monotonic())))
        except subprocess.TimeoutExpired:
            pass
    return True


def kill_child(child):
    if sys.platform == "win32":
        child.kill()
    else:
        try:
            os.killpg(child.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass
    # Stuck in the kernel: the reap stays unconfirmed and returncode stays None.
    exit_confirmed(child, time.monotonic() + REAP_SECONDS)


def stop_child(child, deadline):
    if child.returncode is not None:
        return  # Already reaped: its pid, and so its process group, may belong to another process.
    try:
        if sys.platform == "win32":
            child.send_signal(signal.CTRL_BREAK_EVENT)
        else:
            os.killpg(child.pid, signal.SIGINT)
        if exit_confirmed(child, deadline):
            return
    except OSError:
        pass
    kill_child(child)


def stopped(reason, child):
    return reason if child.returncode is not None else f"{reason}; the killed adapter was not reaped within {REAP_SECONDS} s"


def wait_for_child(child, capability, deadline):
    execution_deadline = deadline if capability != "test" else deadline - CLEANUP_SECONDS
    exit_confirmed(child, execution_deadline)
    # The clock is read after the exit is observed, so an exit that races the deadline is deadline-exceeded.
    if time.monotonic() < execution_deadline:
        return True
    stop_child(child, deadline)
    return False


def artifact_error(root, capability, artifacts, before):
    if capability == "test":
        return None
    for path, previous in before.items():
        current = artifact_snapshot(root, path)
        if current is None or current == previous:
            return f"required artifact was not produced or refreshed: {path}"
    return None


def completed_row(stack, capability, argv, environment, child, artifacts):
    if capability != "test" and child.returncode in (2, 130):
        state = "invalid" if child.returncode == 2 else "interrupted"
    else:
        state = "passed" if child.returncode == 0 else "failed"
    return result(stack, capability, state, argv=argv, environment=environment,
                  childExit=child.returncode, artifacts=artifacts)


def run_row(stack, capability, root, since, forwarded, deadline):
    argv, artifacts, state, reason = prepare_row(stack, capability, root, since)
    if state != "configured":
        return result(stack, capability, state, reason=reason)
    if capability == "test":
        argv += forwarded
    child = None
    environment = {ROW_DEADLINE_ENV: format(deadline, ".9f")}
    try:
        working_directory = contained(root, stack["cwd"])
        before = {item["path"]: artifact_snapshot(root, item["path"]) for item in artifacts
                  if item["required"] and capability != "test"}
        with defer_interrupt():
            if not interrupted:
                child = subprocess.Popen(argv, executable=resolve_executable(argv[0], working_directory), cwd=working_directory, env={**os.environ, "PYTHON": sys.executable, **environment}, creationflags=subprocess.CREATE_NEW_PROCESS_GROUP if sys.platform == "win32" else 0,
                                         start_new_session=sys.platform != "win32")
        with defer_interrupt(False):
            if interrupted:
                raise KeyboardInterrupt
            finished = wait_for_child(child, capability, deadline)
        if not finished:
            return result(stack, capability, "interrupted", argv=argv, environment=environment,
                          childExit=child.returncode, artifacts=artifacts,
                          reason=stopped("row deadline exceeded after adapter cleanup", child))
        row = completed_row(stack, capability, argv, environment, child, artifacts)
        if row["state"] == "interrupted":
            return row
        error = artifact_error(root, capability, artifacts, before)
        if interrupted:
            raise KeyboardInterrupt
        if error:
            return result(stack, capability, "invalid", argv=argv, environment=environment,
                          childExit=child.returncode, artifacts=artifacts, reason=error)
        return row
    except KeyboardInterrupt:
        if child is None:
            return result(stack, capability, "interrupted", argv=argv, environment=environment, artifacts=artifacts, reason="interrupted before adapter launch")
        stop_child(child, time.monotonic() + CLEANUP_SECONDS)
        return result(stack, capability, "interrupted", argv=argv, environment=environment, childExit=child.returncode, artifacts=artifacts, reason=stopped("adapter interrupted after cleanup window", child))
    except (OSError, ContractError) as error:
        return result(stack, capability, "invalid", argv=argv, environment=environment, artifacts=artifacts, childExit=child.returncode if child else None, reason=f"adapter or artifact error: {error}")


INTERRUPTED_BEFORE_COVERAGE = "suite verdict not established: the run was interrupted before the coverage row"


def deferral_applies(stack, capabilities, root):
    if "test" not in capabilities or "coverage" not in capabilities:
        return False
    _, _, coverage_state, _ = prepare_row(stack, "coverage", root)
    if coverage_state != "configured":
        return False
    if "suiteVerdict" not in stack["capabilities"]["coverage"]:
        return False
    _, _, test_state, _ = prepare_row(stack, "test", root)
    return test_state == "configured"


def walk(value, keys):
    for key in keys:
        if not isinstance(value, dict) or key not in value:
            return None
        value = value[key]
    return value


def failure_finding(findings, matcher):
    return next((item for item in findings
                if all(key in item and item[key] == value for key, value in matcher.items())), None)


def named_tests(finding):
    summary = finding.get("failingTestsSummary")
    names = finding.get("failingTests")
    if not isinstance(summary, str) or not isinstance(names, list):
        return ""
    return f"; {summary}" + (f": {', '.join(names)}" if names else "")


def diagnosis_text(finding):
    if not isinstance(finding, dict):
        return ""
    unavailable = finding.get("diagnosisUnavailable")
    path = finding.get("identitiesPath")
    if isinstance(unavailable, str):
        return f"; {unavailable}" + (f" at {path}" if isinstance(path, str) else "")
    parts = [value for value in (finding.get("failureCategory"), finding.get("errorMessage"))
            if isinstance(value, str)]
    if not parts:
        return ""
    return f"; {': '.join(parts)}" + (f" at {path}" if isinstance(path, str) else "")


def suite_verdict(root, stack, coverage_row):
    if coverage_row.get("memoryCapHit"):
        return result(stack, "test", "failed", memoryCapHit=True,
                      reason=f"test verdict derived from the coverage row: {coverage_row['reason']}")
    state = coverage_row["state"]
    if state == "interrupted":
        return result(stack, "test", "interrupted",
                      reason=f"suite verdict not established: the coverage row is {state}")
    if state not in ("passed", "failed"):
        return result(stack, "test", "invalid",
                      reason=f"suite verdict not established: the coverage row is {state}")
    declaration = stack["capabilities"]["coverage"]["suiteVerdict"]
    exit_path = declaration["exit"]
    artifact = next(item["path"] for item in coverage_row["artifacts"] if item["required"])
    unreadable = f'suite verdict not established: {artifact} does not record an integer at {"/".join(exit_path)}'
    try:
        report = json.loads((root / artifact).read_text(encoding="utf-8"))
    except (OSError, UnicodeError, ValueError):
        return result(stack, "test", "invalid", reason=unreadable)
    value = walk(report, exit_path)
    if type(value) is not int:
        return result(stack, "test", "invalid", reason=unreadable)
    # Without a list of finding objects nothing shows the suite passed: the verdict fails closed.
    findings = walk(report, declaration["failure"][:-1])
    if not isinstance(findings, list) or not all(isinstance(item, dict) for item in findings):
        return result(stack, "test", "invalid",
                      reason=f'suite verdict not established: {artifact} does not record a findings list at '
                             f'{"/".join(declaration["failure"][:-1])}')
    # A recorded failure wins over the exit: a selected test that was skipped or did not run fails a run that exited 0.
    finding = failure_finding(findings, declaration["failure"][-1])
    if value == 0 and finding is None:
        return result(stack, "test", "passed", childExit=0,
                      reason=f"test verdict derived from the coverage row: suite exit 0 at {artifact}")
    if finding is not None:
        return result(stack, "test", "failed", childExit=value,
                      reason=f"test verdict derived from the coverage row: suite exit {value} "
                             f"at {artifact}{named_tests(finding)}")
    errors = walk(report, [*declaration["failure"][:-2], "errors"])
    diagnosis = errors[0] if isinstance(errors, list) and errors else None
    return result(stack, "test", "invalid",
                  reason=f"suite verdict not established: the coverage row did not attribute child exit {value} "
                         f"to the suite{diagnosis_text(diagnosis)}")
