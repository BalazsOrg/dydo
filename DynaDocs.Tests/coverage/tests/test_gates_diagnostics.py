"""The `python-dead-code` and `csharp-analyzers` collectors: native diagnostics, the recorded Vulture
correction, and suppression as a finding.

Spec: dydo/reference/coverage-tools-statics.md (Static collectors: `python-dead-code`, `csharp-analyzers`;
"Suppression is itself a finding"); dydo/guides/testing-measurements.md (Recorded gate correction: three
dynamic Vulture uses). The static-gate interpreter and `dotnet` are stand-ins replaying ruff, Vulture and
analyzer SARIF output; the real tools need the held static-gate install (DYD-3389)."""
import json
import unittest

from gates_fixtures import SHELL_STAND_INS, Case

TOOLS = 'DynaDocs.Tests/coverage/'

INTERPRETER = '''import json
calls, answers = {calls!r}, json.loads({answers!r})
with open(calls, "a") as stream:
    stream.write(json.dumps(sys.argv[1:]) + "\\n")
out, code = answers[sys.argv[2]]
sys.stdout.write(out)
raise SystemExit(code)
'''


@SHELL_STAND_INS
class PythonDeadCodeTests(Case):
    def collect(self, ruff=('[]', 0), vulture=('', 0), files=('module.py',)):
        repository = self.repository()
        for name in files:
            repository.write(TOOLS + name, 'X = 1\n')
        calls = repository.scratch.path / 'calls.jsonl'
        repository.interpreter(INTERPRETER.format(calls=str(calls), answers=json.dumps(
            {'ruff': list(ruff), 'vulture': list(vulture)})))
        judged = repository.collect('python', 'python-dead-code')
        return [json.loads(line) for line in calls.read_text(encoding='utf-8').splitlines()], judged

    def test_ruff_f_rules_and_vulture_run_over_every_maintained_source_and_each_report_is_a_finding(self):
        """Job: contract: coverage-tools-statics.md, ruff check --isolated --select F and vulture over every
        maintained Python source; each diagnostic is a finding"""
        calls, judged = self.collect(
            ruff=(json.dumps([{'code': 'F401', 'filename': TOOLS + 'a.py'}]), 1),
            vulture=(f'{TOOLS}b.py:4: unused function \'helper\' (60% confidence)\n', 3), files=('a.py', 'b.py'))

        paths = [TOOLS + 'a.py', TOOLS + 'b.py']
        self.assertEqual([['-m', 'ruff', 'check', '--isolated', '--select', 'F', '--output-format', 'json', *paths],
                          ['-m', 'vulture', *paths]], calls)
        self.assertEqual([('ruff', None), ('vulture', TOOLS + 'b.py')],
                         [(row['gate'], row.get('path')) for row in judged['python-dead-code']['findings']])
        self.assertEqual(1, judged.exit)

    def test_the_three_recorded_dynamic_uses_move_to_semantic_uses_and_nothing_else_does(self):
        """Job: contract: testing-measurements.md, the three exact (path, message) pairs move out of the
        findings into semantic_uses tagged with their witness; the same message at another path, or another
        message at the same path, stays a finding"""
        lines = [f"{TOOLS}python_coverage.py:9: unused function 'startup_from_environment' (60% confidence)",
                 f"{TOOLS}windows_job.py:20: unused attribute 'cb' (60% confidence)",
                 f"{TOOLS}windows_job.py:21: unused attribute 'flags' (60% confidence)",
                 f"{TOOLS}other.py:3: unused attribute 'cb' (60% confidence)",
                 f"{TOOLS}windows_job.py:30: unused attribute 'size' (60% confidence)"]
        _calls, judged = self.collect(vulture=('\n'.join(lines) + '\n', 3),
                                      files=('python_coverage.py', 'windows_job.py', 'other.py'))

        row = judged['python-dead-code']
        self.assertEqual([('python_coverage.py', 'python-coverage-startup'), ('windows_job.py', 'windows-native-abi'),
                          ('windows_job.py', 'windows-native-abi')],
                         [(use['path'].removeprefix(TOOLS), use['witness']) for use in row['facts']['semantic_uses']])
        self.assertEqual([(TOOLS + 'other.py', 3), (TOOLS + 'windows_job.py', 30)],
                         [(finding['path'], finding['line']) for finding in row['findings']])

    def test_a_tool_that_fails_to_run_or_says_something_unreadable_is_a_gap(self):
        """Job: contract: coverage-tools-statics.md, the dead-code gate is ruff and Vulture's measured
        report, so a ruff exit beyond 1, a Vulture exit beyond its finding exit 3, or a Vulture line it cannot
        read, is missing measurement"""
        for name, ruff, vulture, message in (
                ('ruff exit 2', ('[]', 2), ('', 0), 'Ruff execution failure'),
                ('vulture exit 1', ('[]', 0), ('', 1), 'Vulture execution failure'),
                ('vulture unreadable', ('[]', 0), ('Traceback (most recent call last):\n', 3),
                 'Unrecognized pinned Vulture output')):
            with self.subTest(name):
                _calls, judged = self.collect(ruff=ruff, vulture=vulture)

                self.assertIn(message, judged.messages('python-dead-code'))
                self.assertEqual(2, judged.exit)


DOTNET = '''import json, os
diagnostics = json.loads({diagnostics!r})
args = sys.argv[1:]
with open({calls!r}, "a") as stream:
    stream.write(json.dumps(args) + "\\n")
log = [arg for arg in args if arg.startswith("-p:ErrorLog=")]
if not log:
    raise SystemExit({prepare})
# Like the compiler, write analyzer SARIF only when the analyzers run in this build.
if {write_sarif} and "-p:RunAnalyzers=true" in args and "-p:RunAnalyzersDuringBuild=true" in args:
    root = os.getcwd()
    for row in diagnostics:
        for location in row["locations"]:
            location["resultFile"]["uri"] = location["resultFile"]["uri"].replace("@ROOT@", root)
    with open(log[0].split("=", 1)[1], "w") as stream:
        json.dump({{"version": "1.0.0", "runs": [{{"results": diagnostics}}]}}, stream)
raise SystemExit({exit})
'''


def sarif(rule, level, suppressed=False, path='App/App.cs'):
    row = {'ruleId': rule, 'level': level, 'message': rule + ' message',
           'locations': [{'resultFile': {'uri': f'file://@ROOT@/{path}',
                                         'region': {'startLine': 2, 'startColumn': 1, 'endLine': 2, 'endColumn': 9}}}]}
    if suppressed:
        row['suppressionStates'] = ['suppressedInSource']
    return row


@SHELL_STAND_INS
class CSharpAnalyzerTests(Case):
    def collect(self, diagnostics, prepare=0, exit=0, write_sarif=True):
        repository = self.repository()
        repository.write('App/App.csproj', '<Project />\n')
        repository.write('App/App.cs', 'namespace App { class C { int F() { return 1; } } }\n')
        calls = repository.scratch.path / 'dotnet-calls.jsonl'
        repository.program('dotnet', DOTNET.format(diagnostics=json.dumps(diagnostics), prepare=prepare, exit=exit,
                                                   write_sarif=write_sarif, calls=str(calls)))
        projects = [{'path': 'App/App.csproj', 'test': False, 'compile': ['App/App.cs'], 'assembly': None}]
        judged = repository.collect('dotnet', 'csharp-analyzers', projects=projects)
        self.calls = [json.loads(line) for line in calls.read_text(encoding='utf-8').splitlines()]
        return judged

    def test_a_suppressed_diagnostic_on_maintained_source_is_itself_a_finding(self):
        """Job: contract: coverage-tools-statics.md, two dotnet build passes per project, the second with
        RunAnalyzers and an ErrorLog; a suppressed analyzer diagnostic on maintained source is reported as
        maintained-diagnostic-suppression, an unsuppressed warning or error is an analyzer finding, and a
        note is none"""
        judged = self.collect([sarif('CA1822', 'warning', suppressed=True), sarif('CA2000', 'error'),
                               sarif('IDE0005', 'note')], exit=1)

        self.assertEqual([('build', 'App/App.csproj', False), ('build', 'App/App.csproj', True)],
                         [(call[0], call[1], '-p:RunAnalyzers=true' in call and any(
                             arg.startswith('-p:ErrorLog=') for arg in call)) for call in self.calls])
        self.assertEqual([('maintained-diagnostic-suppression', 'CA1822'), ('csharp-analyzer', 'CA2000')],
                         [(row['gate'], row['rule']) for row in judged['csharp-analyzers']['findings']])
        self.assertEqual(1, judged.exit)

    def test_an_analyzer_pass_that_leaves_no_complete_report_is_a_gap(self):
        """Job: contract: coverage-tools-statics.md, two dotnet build passes per project, the second writing
        the SARIF the findings come from, so a failed first pass, a missing SARIF, or a failed build whose
        SARIF holds no diagnostic is missing measurement"""
        for name, options, message in (
                ('first pass failed', {'prepare': 1}, 'Native analyzer preparation build failed'),
                ('no SARIF', {'write_sarif': False}, 'Missing native analyzer SARIF'),
                ('failed without diagnostics', {'exit': 1}, 'Build failed without complete analyzer diagnostics')):
            with self.subTest(name):
                judged = self.collect([], **options)

                self.assertIn(message, judged.messages('csharp-analyzers'))
                self.assertEqual(2, judged.exit)


if __name__ == '__main__':
    unittest.main()
