"""Scratch roots, a clean child environment and stand-in programs for the platform tooling rows (DYD-3379).

Every child process these rows start gets an environment built here from nothing but the runner's PATH:
a scratch HOME and TMPDIR, an empty global git config with the system config off, and no BASH_ENV, XDG,
GIT_*, PYTHON* or proxy variable from the runner. A stand-in program is a Python script run by this
interpreter; its folder goes first on PATH and must not hold the path separator."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile

TOOLS = Path(__file__).resolve().parents[1]
REPOSITORY = TOOLS.parents[1]
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))


def lf_sha256(text):
    """The SHA-256 the selections pin: the source's bytes with line endings normalized to LF."""
    return hashlib.sha256(text.replace('\r\n', '\n').encode('utf-8')).hexdigest()


def write(path, text, newline='\n'):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(text.replace('\n', newline).encode('utf-8'))
    return path


def write_json(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, indent=2), encoding='utf-8')
    return path


class Scratch:
    """One case's scratch folder, removed when the case ends."""

    def __init__(self, case):
        temp = Path(tempfile.gettempdir()).resolve()
        if temp.parent == temp:  # checked before anything is allocated there
            raise RuntimeError(f'the temp folder resolves to the filesystem root {temp}')
        holder = tempfile.TemporaryDirectory(prefix='dydo-platforms-', dir=temp)
        case.addCleanup(holder.cleanup)
        self.path = Path(holder.name).resolve()
        if os.pathsep in str(self.path):
            raise RuntimeError(f'the temp folder {self.path} holds {os.pathsep!r}; it cannot go on PATH')
        for name in ('home', 'tmp', 'bin'):
            (self.path / name).mkdir()
        self.gitconfig = self.path / 'gitconfig'
        self.gitconfig.write_text('', encoding='utf-8')

    def folder(self, name):
        path = self.path / name
        path.mkdir(parents=True)
        return path

    def environment(self):
        """A child environment from nothing: the runner's PATH behind the stand-ins, and scratch homes."""
        inherited = [entry for entry in os.environ.get('PATH', '').split(os.pathsep) if entry]
        return {'PATH': os.pathsep.join([str(self.path / 'bin'), *inherited]),
                'HOME': str(self.path / 'home'), 'TMPDIR': str(self.path / 'tmp'), 'LANG': 'C.UTF-8',
                'GIT_CONFIG_GLOBAL': str(self.gitconfig), 'GIT_CONFIG_NOSYSTEM': '1'}

    def program(self, name, body):
        """A stand-in executable `name` on the child PATH, run by this interpreter in isolated mode."""
        return write_program(self.path / 'bin' / name, body)

    def git(self, root, *args):
        return subprocess.run(['git', '-c', 'core.hooksPath=', *args], cwd=root, env=self.environment(),
                              check=True, capture_output=True, text=True).stdout.strip()

    def commit(self, root):
        """`root` as a clean checkout of one commit; returns that commit."""
        self.git(root, 'init', '-q', '-b', 'main')
        self.git(root, 'add', '-A')
        self.git(root, '-c', 'user.name=fixture', '-c', 'user.email=fixture@example.invalid',
                 '-c', 'commit.gpgsign=false', 'commit', '-q', '-m', 'fixture')
        return self.git(root, 'rev-parse', 'HEAD')


def launcher(body):
    """An executable script's bytes: /bin/sh runs this interpreter in isolated mode on `body`, read from a
    here-document, so an interpreter path holding spaces or quotes still launches. In `body`,
    `sys.argv[0]` is the script's own path and `sys.argv[1:]` its arguments."""
    interpreter = "'" + sys.executable.replace("'", "'\\''") + "'"
    preamble = 'import sys\nsys.argv = sys.argv[1:]\n'
    return (f"#!/bin/sh\nexec {interpreter} -I - \"$0\" \"$@\" <<'DYDO_STAND_IN'\n{preamble}{body}\n"
            "DYDO_STAND_IN\n").encode('utf-8')


def write_program(path, body):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(launcher(body))
    path.chmod(0o755)
    return path
