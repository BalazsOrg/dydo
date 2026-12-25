"""A verification run's folder: whose it is, and which driver holds it."""
from contextlib import contextmanager
import json
import os
from pathlib import Path
import re
import stat
import tempfile
import uuid

from posix_owner import require, settled, write_json

ROOT = Path(__file__).resolve().parents[4]
WINDOWS = os.name == "nt"
# /tmp is every user's; Windows has a temporary folder for each.
RUNS = Path(tempfile.gettempdir()) / ("dydo-verification" if WINDOWS else f"dydo-verification-{os.getuid()}")


def no_links(path):
    """Reject reparse points as well as symlinks, including every existing ancestor."""
    for part in (path, *path.parents):
        try:
            attributes = part.lstat()
        except FileNotFoundError:
            continue
        require(not stat.S_ISLNK(attributes.st_mode), f"Linked path: {part}")
        require(not getattr(attributes, "st_file_attributes", 0) & 0x400,
                f"Reparse path: {part}")


def inspect_tree(path):
    no_links(path)
    for directory, folders, files in os.walk(path, followlinks=False):
        for name in folders + files:
            no_links(Path(directory) / name)


def private_runs():
    """Refuse a folder of runs that another user made or can enter: receipts hold the candidate's uncommitted changes."""
    no_links(RUNS)
    if not WINDOWS:
        attributes = RUNS.lstat()
        require(attributes.st_uid == os.getuid(), f"{RUNS} belongs to another user")
        require(not attributes.st_mode & 0o077, f"{RUNS} is open to other users; it must have mode 0700")


def allocate():
    no_links(RUNS)
    RUNS.mkdir(mode=0o700, exist_ok=True)
    private_runs()
    run = RUNS / uuid.uuid4().hex
    run.mkdir()
    (run / "evidence").mkdir()
    (run / "scratch").mkdir()
    write_json(run / "owner.json", {"schema": 1, "run": str(run), "checkout": str(ROOT)})
    write_json(run / "state.json", {"phase": "starting"})
    return run


def owned(value):
    run = Path(value).absolute()
    require(run.parent == RUNS.absolute() and re.fullmatch(r"[0-9a-f]{32}", run.name),
            "Foreign run path")
    private_runs()
    inspect_tree(run)
    owner = json.loads((run / "owner.json").read_text(encoding="utf-8"))
    require(owner == {"schema": 1, "run": str(run), "checkout": str(ROOT)},
            "Foreign run owner")
    return run


def require_settled(run):
    for receipt in (run / "evidence").glob("*/result.json"):
        settled(json.loads(receipt.read_text(encoding="utf-8")))


@contextmanager
def exclusive(run):
    """Hold the run through its `busy` file."""
    lock = run / "busy"
    if WINDOWS:
        with lock.open("x", encoding="utf-8") as handle:
            handle.write(str(os.getpid()))
        try:
            yield
        finally:
            lock.unlink()
        return
    import fcntl
    descriptor = os.open(lock, os.O_RDWR | os.O_CREAT | os.O_NOFOLLOW, 0o600)
    try:
        # The kernel frees this lock when its holder dies, so a pid that another process has by now cannot mislead.
        try:
            fcntl.flock(descriptor, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except BlockingIOError:
            raise ValueError(f"Busy: driver {os.read(descriptor, 32).decode()} holds this run") from None
        # The last holder may have removed the file between the open and the lock.
        require(lock.exists() and os.path.samestat(lock.stat(), os.fstat(descriptor)), "Busy: the run just changed hands")
        if os.read(descriptor, 32):
            require_settled(run)
        os.ftruncate(descriptor, 0)
        os.pwrite(descriptor, str(os.getpid()).encode(), 0)
        try:
            yield
        finally:
            lock.unlink()
    finally:
        os.close(descriptor)
