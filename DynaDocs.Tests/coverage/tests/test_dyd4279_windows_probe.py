"""TEMPORARY, DYD-4279: hosted Windows runs the whole Node suite and three open questions. Removed before review."""
import os
import re
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[3]
TESTS = ROOT / 'DynaDocs.Tests/coverage/tests'
PROGRAMS = ROOT / 'skills/productivity/animatic/scripts/programs.mjs'

# Prints its command line as an ANSI program gets it: one line per question mark, quote and backslash counted.
ANSI = r'''
using System; using System.Runtime.InteropServices;
static class Program {
    [DllImport("kernel32.dll")] static extern IntPtr GetCommandLineA();
    static void Main() {
        var line = Marshal.PtrToStringAnsi(GetCommandLineA());
        int quotes = 0; bool escaped = false;
        foreach (var c in line) if (c == '"') quotes++;
        for (int i = 1; i < line.Length; i++) if (line[i] == '"' && line[i - 1] == '\\') escaped = true;
        Console.WriteLine("quotes " + quotes + ", a backslash before a quote " + escaped);
    }
}
'''
FILL = r'''
import { spawnSync } from "node:child_process";
import { pathToFileURL } from "node:url";
const [module, program] = process.argv.slice(2);
const { fillCommand, shellOptions } = await import(pathToFileURL(module).href);
const text = "a\u02bab\u030ec\u301dd\u301ee\uff02f";
for (const [name, line] of [["quotes", text], ...["\u00a5", "\u20a9", "\u2216", "\uff3c"].map(end => ["end " + escape(end), "x" + end])]) {
  const command = fillCommand(`"${program}" {text}`, { text: line, out: "C:\\x" });
  const done = spawnSync(command, [], { ...shellOptions(), encoding: "utf8" });
  console.log(name, "|", done.stdout.trim(), done.stderr.trim());
}
'''


def say(line):
    sys.stderr.write(f'PROBE {ascii(str(line))}\n')


def node(*arguments, cwd=ROOT):
    done = subprocess.run(['node', '--disable-warning=ExperimentalWarning', *map(str, arguments)], cwd=cwd,
                          capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=1500)
    return done.returncode, done.stdout + done.stderr


def suite():
    code, output = node('DynaDocs.Tests/coverage/node_tests.cjs')
    say(f'whole Node suite exit {code}')
    for line in output.splitlines():
        if re.search(r'\u2716|\u2139 (tests|pass|fail|skipped)|voice program|current folder|cannot be given', line):
            say(line[:220])
    windows, output = node('--test', 'skills/engineering/statechart/scripts/test/windows.test.ts')
    say(f'windows.test.ts exit {windows}')
    return code or windows


def plant():
    before = PROGRAMS.read_bytes()
    text = before.decode('utf-8')
    old = '.replace(QUOTE, "\'").replace(ESCAPE, "$& ")'
    say(f'look-alike plant fits: {text.count(old)}')
    try:
        PROGRAMS.write_bytes(text.replace(old, '.replace(/"/g, "\'")').encode('utf-8'))
        code, output = node('--test', TESTS / 'animatic-voice.test.mjs')
        ansi('without the look-alikes')
    finally:
        PROGRAMS.write_bytes(before)
    say(f'plant without the look-alikes: exit {code}, red {len(set(re.findall(chr(0x2716) + " (.*?) [(]", output)))}')


def ansi(label):
    with tempfile.TemporaryDirectory() as folder:
        source, program = Path(folder) / 'ansi.cs', Path(folder) / 'ansi.exe'
        source.write_text(ANSI, encoding='utf-8')
        (Path(folder) / 'fill.mjs').write_text(FILL, encoding='utf-8')
        compiler = Path(os.environ['SystemRoot']) / 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
        built = subprocess.run([str(compiler), '/nologo', f'/out:{program}', str(source)], capture_output=True, text=True)
        say(f'ansi {label}: compiler exit {built.returncode} {built.stdout.strip()[:200]}')
        for line in node(Path(folder) / 'fill.mjs', PROGRAMS, program)[1].splitlines():
            say(f'ansi {label}: {line[:200]}')


def shim():
    """PR 577's shim-death test against an owner that neither shares its launcher's job nor ends at EOF."""
    source = subprocess.run(['git', 'show', 'origin/dyd-4242-windows-release-trial:npm/test/statechart.test.cjs'], cwd=ROOT,
                            capture_output=True, text=True, encoding='utf-8', check=True).stdout
    outlives = [('bin/dydo.cjs', 'windowsHide: statechart,', 'windowsHide: statechart, detached: statechart,'),
                ('test/statechart.test.cjs', 'clearTimeout(deadline);', '')]
    written = [('test/statechart.test.cjs', "console.log('owner outlived the shim');", "require('node:fs').writeSync(1, 'owner outlived the shim');")]
    for label, edits in (('healthy launcher', []), ('owner outlives, as in PR 577', outlives), ('owner outlives, written at once', outlives + written),
                         ('healthy launcher, written at once', written)):
        with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as folder:
            copy = Path(folder) / 'npm'
            shutil.copytree(ROOT / 'npm', copy)
            (copy / 'test/statechart.test.cjs').write_text(source, encoding='utf-8')
            for file, old, new in edits:
                text = (copy / file).read_text(encoding='utf-8')
                assert text.count(old) == 1, (label, old)
                (copy / file).write_text(text.replace(old, new), encoding='utf-8')
            code, output = node('--test', '--test-name-pattern', 'shim death', copy / 'test/statechart.test.cjs')
            lines = [line.strip()[:120] for line in output.splitlines() if re.search(r'[\u2716\u2714] statechart|^\s*owner ', line)]
            say(f'shim, {label}: exit {code}, {list(dict.fromkeys(lines))[:5]}')


@unittest.skipUnless(sys.platform == 'win32', 'a probe of hosted Windows')
class Probe(unittest.TestCase):
    def test_probe(self):
        code = suite()
        for part in (lambda: ansi('with the fix'), plant, shim):
            try:
                part()
            except Exception as error:  # one question's fault must not hide the other's answer
                say(f'a part failed: {error!r}')
        self.assertEqual(0, code)
