"""Fixtures for running a workflow step's own script, for the workflow guard tests: a private checkout of copies,
paths checked to stay inside it, a modelled Windows runner, and TRX reports."""
import os
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
RESULTS = 'DynaDocs.Tests/coverage/results'


def bare_environment():
    return {'SYSTEMROOT': os.environ['SYSTEMROOT']} if sys.platform == 'win32' else {}


def trx(passed, skipped=()):
    tests = [*passed, *skipped]
    results = ''.join(f'<UnitTestResult testId="t{index}" testName="{name}" outcome="'
                      f'{"Passed" if name in passed else "NotExecuted"}" />' for index, name in enumerate(tests))
    definitions = ''.join(f'<UnitTest id="t{index}" name="{name}"><TestMethod className="{name.rsplit(".", 1)[0]}" '
                          f'name="{name.rsplit(".", 1)[1]}" /></UnitTest>' for index, name in enumerate(tests))
    return ('<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">'
            f'<Results>{results}</Results><TestDefinitions>{definitions}</TestDefinitions></TestRun>')


def contained(relative, base=''):
    """A repository-relative path that stays inside `base`, read with both `/` and `\\` as separators, as Windows
    reads it: no root, no drive, no empty or `..` part."""
    parts = re.split(r'[\\/]', relative)
    return (not re.match(r'[\\/]|[A-Za-z]:', relative) and '' not in parts and '..' not in parts
            and (not base or '/'.join(parts).startswith(base + '/')))


def within(path, root):
    return path.resolve() == root.resolve() or root.resolve() in path.resolve().parents


def checkout(folder, selection, tests=False):
    """A private checkout holding copies, never links, of what a workflow step reads: the coverage tools, their pins,
    the selection, each native source it pins and, with `tests`, the test sources. Every path is checked to stay
    inside both the repository and the checkout before anything is made."""
    private = Path(folder) / 'checkout'
    tools = ROOT / 'DynaDocs.Tests/coverage'
    for path in selection['native']:
        if not (contained(path) and within(ROOT / path, ROOT) and within(private / path, private)):
            raise AssertionError(f'the selection names a native source outside the checkout: {path!r}')
    files = [*tools.glob('*.py'), tools / 'dotnet-platforms.json', tools / '.python-version',
             tools / 'requirements.lock', *(ROOT / path for path in selection['native'])]
    if tests:
        files += [path for path in (ROOT / 'DynaDocs.Tests').rglob('*.cs') if not {'bin', 'obj'} & set(path.parts)]
    for source in files:
        copy = private / source.relative_to(ROOT)
        copy.parent.mkdir(parents=True, exist_ok=True)
        copy.write_bytes(source.read_bytes())
    (private / RESULTS).mkdir()
    return private


# The runner a Windows job gets, for one step: the platform, the checkout of the dispatched commit, the Python that
# setup-python installs from the repository's pin with the locked packages, and the SDK that setup-dotnet installs.
# A command the step runs that this runner does not model fails the step.
WINDOWS_RUNNER = r'''
import importlib.metadata, platform, re, subprocess, sys
from pathlib import Path
sdk, sha = sys.argv[1], sys.argv[2]
script = sys.stdin.read()
sys.platform = 'win32'
tools = Path('DynaDocs.Tests/coverage')
pin = (tools / '.python-version').read_text(encoding='utf-8').strip()
locked = dict(re.fullmatch(r'([A-Za-z0-9_.-]+)==(\S+)', line).groups()
              for line in (tools / 'requirements.lock').read_text(encoding='utf-8').splitlines())
platform.python_version = lambda: pin
importlib.metadata.version = lambda name: locked[name]
answers = {('git', 'rev-parse', 'HEAD'): sha + '\n', ('git', 'status', '--porcelain'): '', ('dotnet', '--version'): sdk + '\n'}
def check_output(argv, text=False, **_):
    answer = answers[tuple(argv)]
    return answer if text else answer.encode()
subprocess.check_output = check_output
exec(compile(script, 'step', 'exec'), {'__name__': '__main__'})
'''


def step_environment(step, values):
    """The step's `env:` as the runner sets it, each `${{ … }}` replaced from `values`."""
    def expand(text):
        return re.sub(r'\$\{\{ ([\w.]+) \}\}', lambda match: values[match[1]], text)
    return {name: expand(value) for name, value in step.get('env', {}).items()}
