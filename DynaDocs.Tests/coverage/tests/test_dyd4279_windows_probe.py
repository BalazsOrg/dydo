"""TEMPORARY, DYD-4279: hosted Windows runs the voice tests, the plants, and two open questions. Removed before review."""
import json
import os
import re
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
TESTS = ROOT / 'DynaDocs.Tests/coverage/tests'
SCRIPTS = ROOT / 'skills/productivity/animatic/scripts'
PLANTS = (
    ('the switch', 'programs.mjs', ', NoDefaultCurrentDirectoryInExePath: "1"', '', ['animatic-voice']),
    ('full PATH entries only', 'programs.mjs', 'PATH: folders().join(";")', 'PATH: process.env.PATH', ['animatic-voice']),
    ('the full path of cmd.exe', 'programs.mjs', 'path.join(process.env.SystemRoot ?? "C:\\\\Windows", "System32", "cmd.exe")', 'true', ['animatic-voice']),
    ('the double quotes', 'programs.mjs', 'return quoted ? word : `"${word}"`;', "return `'${value}'`;", ['animatic-voice']),
    ('the percent signs', 'programs.mjs', """.replace(/(\\\\*)%/g, '$1$1"^%"')""", '', ['animatic-voice']),
    ('program() in stitch.mjs', 'stitch.mjs', 'spawnSync(program("ffmpeg"), ', 'spawnSync("ffmpeg", ', ['animatic', 'animatic-output']),
)


def say(line):
    sys.stderr.write(f'PROBE {ascii(str(line))}\n')


def node(*files, cwd=ROOT, pattern=None):
    chosen = ['--test-name-pattern', pattern] if pattern else []
    done = subprocess.run(['node', '--disable-warning=ExperimentalWarning', '--test', *chosen, *map(str, files)], cwd=cwd,
                          capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=1500)
    return done.returncode, done.stdout + done.stderr


def suite():
    files = [*sorted(TESTS.glob('animatic*.test.mjs')), 'lint/structure/check-structure.test.mjs',
             'skills/engineering/statechart/scripts/test/windows.test.ts']
    code, output = node(*files)
    say(f'suite exit {code}')
    for line in output.splitlines():
        if re.search(r'\u2716|\u2139 (tests|pass|fail|skipped)|voice|Assertion|bare name', line):
            say(line[:300])
    return code


def plants():
    for name, file, old, new, tests in PLANTS:
        path = SCRIPTS / file
        before = path.read_bytes()
        text = before.decode('utf-8')
        if text.count(old) != 1:
            say(f'plant without {name}: does not fit here')
            continue
        try:
            path.write_bytes(text.replace(old, new).encode('utf-8'))
            code, output = node(*(TESTS / f'{test}.test.mjs' for test in tests))
        finally:
            path.write_bytes(before)
        failed = sorted({line.strip()[:110] for line in output.splitlines() if '\u2716' in line and 'failing tests' not in line})
        say(f'plant without {name}: exit {code}, red: {failed[:6]}')


def shim():
    """An owner that neither shares its launcher's job nor ends at EOF, so it outlives a killed launcher."""
    with tempfile.TemporaryDirectory() as folder:
        copy = Path(folder) / 'npm'
        subprocess.run([sys.executable, '-c', 'import shutil, sys; shutil.copytree(*sys.argv[1:])', str(ROOT / 'npm'), str(copy)], check=True)
        for file, old, new in (('bin/dydo.cjs', 'windowsHide: statechart,', 'windowsHide: statechart, detached: statechart,'),
                               ('test/statechart.test.cjs', 'clearTimeout(deadline);', '')):
            text = (copy / file).read_text(encoding='utf-8')
            say(f'shim plant fits {file}: {text.count(old)}')
            (copy / file).write_text(text.replace(old, new), encoding='utf-8')
        code, output = node(copy / 'test/statechart.test.cjs', pattern='shim death')
        lines = [line.strip()[:160] for line in output.splitlines() if re.search(r'\u2716|\u2714|native output|outlived|owner EOF', line)]
        say(f'shim plant: exit {code}, {list(dict.fromkeys(lines))[:8]}')


def guard():
    """DYD-4270: the same path as C:/ and as Git Bash writes it, /c/."""
    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as folder:
        base = Path(os.path.realpath(folder))
        project = base / 'project'
        project.mkdir()
        built = subprocess.run(['dotnet', 'build', 'DynaDocs.csproj', '-c', 'Debug', '-o', str(base / 'bin')], cwd=ROOT, capture_output=True, text=True)
        say(f'dydo build exit {built.returncode}')
        dydo = str(base / 'bin/dydo.exe')
        env = {name: value for name, value in os.environ.items() if not name.startswith('GIT_')}
        env.update(CLAUDE_CONFIG_DIR=str(base / 'claude'), CODEX_HOME=str(base / 'codex'))
        for command in (['git', 'init', '-q', '-b', 'main'], [dydo, 'init', 'none']):
            say(f'{command[-1]}: exit {subprocess.run(command, cwd=project, env=env, capture_output=True, text=True).returncode}')
        drive = project.as_posix()
        mount = f'/{drive[0].lower()}{drive[2:]}'
        calls = [('Bash', {'command': f'rm {root}/{name}'}) for name in ('dydo/index.md', 'dydo/_system/x.md', '.git/dydo/guard-lift.log', 'config/.env')
                 for root in (drive, mount)]
        calls += [('Write', {'file_path': f'{root}/dydo/index.md', 'content': 'x'}) for root in (drive, mount)]
        calls += [('Bash', {'command': 'rm "dydo\\index.md"'}), ('Bash', {'command': 'rm dydo/index.md'})]
        for tool, value in calls:
            payload = {'session_id': 's', 'hook_event_name': 'PreToolUse', 'tool_name': tool, 'tool_input': value}
            answer = subprocess.run([dydo, 'guard'], cwd=project, env=env, input=json.dumps(payload), capture_output=True, text=True, timeout=60)
            denied = '"deny"' in answer.stdout or answer.returncode == 2
            shown = (value.get('command') or value['file_path']).replace(mount, '/c/...').replace(drive, 'C:/...')
            say(f"guard {'refuses' if denied else 'ALLOWS '} {tool} {shown}")


@unittest.skipUnless(sys.platform == 'win32', 'a probe of hosted Windows')
class Probe(unittest.TestCase):
    def test_probe(self):
        code = suite()
        plants()
        for part in (shim, guard):
            try:
                part()
            except Exception as error:  # one question's fault must not hide the other's answer
                say(f'{part.__name__}: {error!r}')
        self.assertEqual(0, code)
