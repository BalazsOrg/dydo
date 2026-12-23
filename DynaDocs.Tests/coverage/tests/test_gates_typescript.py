"""The `typescript-build` and `typescript-lint` collectors of the `viewer` and `statechart` rows.

Spec: dydo/reference/coverage-tools-statics.md (Static collectors: the two `typescript-build` rows and the
viewer's `typescript-lint`; the paragraphs on byte-identical upstream files and on suppression). The `pnpm`
and `node` they start are stand-ins that record their arguments and replay compiler or ESLint output."""
import json
import unittest

from gates_fixtures import SHELL_STAND_INS, Case, git_blob, provenance

STATECHART = 'skills/engineering/statechart/scripts/'
UPSTREAM = 'export const ir = 1;\n'
UNUSED = ('TS6133', 'TS6138', 'TS6192', 'TS6196', 'TS6198', 'TS6199', 'TS6205')

TOOL = '''import json, os
with open({calls!r}, "a") as stream:
    stream.write(json.dumps(sys.argv[1:]) + "\\n")
report = {report!r}
if report is not None and "--output-file" in sys.argv:
    with open(sys.argv[sys.argv.index("--output-file") + 1], "w") as stream:
        stream.write(report.replace("@ROOT@", os.getcwd()))
sys.stdout.write({output!r})
raise SystemExit({exit})
'''


def diagnostic(path, code, line=3):
    return f'{path}({line},5): error {code}: message for {code}.\n'


class Stage:
    def __init__(self, case, program, output='', exit=0, report=None):
        self.repository = case.repository()
        self.calls = self.repository.scratch.path / 'calls.jsonl'
        self.repository.program(program, TOOL.format(calls=str(self.calls), output=output, exit=exit,
                                                     report=None if report is None else json.dumps(report)))

    def calls_made(self):
        return [json.loads(line) for line in self.calls.read_text(encoding='utf-8').splitlines()]


@SHELL_STAND_INS
class StatechartTypecheckTests(Case):
    def typecheck(self, output, exit=1):
        stage = Stage(self, 'node', output, exit)
        stage.repository.write(STATECHART.removesuffix('scripts/') + 'PROVENANCE.md',
                               provenance('b' * 40, {'scripts/ir.ts': git_blob(UPSTREAM.encode())}))
        stage.repository.write(STATECHART + 'ir.ts', UPSTREAM)
        stage.repository.write(STATECHART + 'run.ts', 'export const run = 1;\n')
        return stage, stage.repository.collect('statechart', 'typescript-build')

    def test_the_package_is_compiled_by_the_viewers_locked_typescript_over_its_own_tsconfig(self):
        """Job: contract: coverage-tools-statics.md, node viewer/node_modules/typescript/bin/tsc -p
        <statechart tsconfig> --typeRoots viewer/node_modules/@types --pretty false"""
        stage, judged = self.typecheck('', exit=0)

        [call] = stage.calls_made()
        root = str(stage.repository.root)
        self.assertEqual([root + '/viewer/node_modules/typescript/bin/tsc', '-p', STATECHART + 'tsconfig.json',
                          '--typeRoots', root + '/viewer/node_modules/@types', '--pretty', 'false'], call)
        self.assertEqual('pass', judged['typescript-build']['status'])

    def test_an_unused_binding_in_a_byte_identical_upstream_file_is_listed_not_judged(self):
        """Job: contract: coverage-tools-statics.md, each of the seven unused-binding codes in a
        byte-identical upstream file is listed as upstreamUnusedBindings; the same code in a measured file,
        and any other error in the upstream file, is a finding"""
        output = ''.join(diagnostic(STATECHART + 'ir.ts', code) for code in UNUSED)
        output += diagnostic(STATECHART + 'ir.ts', 'TS2322') + diagnostic(STATECHART + 'run.ts', 'TS6133')

        _stage, judged = self.typecheck(output)

        row = judged['typescript-build']
        self.assertEqual(list(UNUSED), [held['code'] for held in row['facts']['upstreamUnusedBindings']])
        self.assertEqual([(STATECHART + 'ir.ts', 'TS2322'), (STATECHART + 'run.ts', 'TS6133')],
                         [(finding['path'], finding['code']) for finding in row['findings']])
        self.assertEqual(1, judged.exit)

    def test_a_failed_compile_without_an_attributable_diagnostic_is_a_gap(self):
        """Job: contract: coverage-tools-statics.md, a diagnostic the row cannot attribute, or a nonzero exit
        with none, is a gap"""
        for name, output in (('no diagnostic', 'tsc crashed\n'),
                             ('unattributable', diagnostic(STATECHART + 'run.ts', 'TS2322')
                              + 'error TS5083: Cannot read file tsconfig.base.json.\n')):
            with self.subTest(name):
                _stage, judged = self.typecheck(output)

                self.assertEqual(['Statechart typecheck failed without an accounted compiler diagnostic'],
                                 judged.messages('typescript-build'))
                self.assertEqual(2, judged.exit)


@SHELL_STAND_INS
class ViewerTypecheckTests(Case):
    def typecheck(self, output, exit):
        stage = Stage(self, 'pnpm', output, exit)
        stage.repository.write('viewer/src/app.ts', 'export const app = 1;\n')
        return stage, stage.repository.collect('viewer', 'typescript-build')

    def test_each_compiler_diagnostic_line_is_a_finding(self):
        """Job: contract: coverage-tools-statics.md, pnpm -C viewer run typecheck; each file(line,col):
        error TSnnnn line is a finding"""
        stage, judged = self.typecheck(diagnostic('src/app.ts', 'TS2322', 7) + diagnostic('src/b.ts', 'TS6133'), 2)

        self.assertEqual([['-C', 'viewer', 'run', 'typecheck']], stage.calls_made())
        self.assertEqual([('viewer/src/app.ts', '7', 'TS2322'), ('viewer/src/b.ts', '3', 'TS6133')],
                         [(row['path'], row['line'], row['code']) for row in judged['typescript-build']['findings']])
        self.assertEqual(1, judged.exit)

    def test_a_nonzero_exit_with_no_diagnostic_is_a_gap(self):
        """Job: contract: coverage-tools-statics.md, a nonzero typecheck exit with no diagnostic is a gap"""
        _stage, judged = self.typecheck('ERR_PNPM_NO_SCRIPT\n', 1)

        self.assertEqual(['Viewer typecheck failed without a compiler diagnostic'], judged.messages('typescript-build'))
        self.assertEqual(2, judged.exit)


@SHELL_STAND_INS
class ViewerLintTests(Case):
    def lint(self, exit, report):
        stage = Stage(self, 'pnpm', '', exit, report)
        stage.repository.write('viewer/src/app.ts', 'export const app = 1;\n')
        return stage, stage.repository.collect('viewer', 'typescript-lint')

    def test_every_message_warnings_included_is_a_finding_and_inline_config_is_off(self):
        """Job: contract: coverage-tools-statics.md, pnpm -C viewer run lint --no-inline-config --format json
        --output-file <raw>/eslint.json; every message, warnings included, is a finding"""
        report = [{'filePath': '@ROOT@/viewer/src/app.ts',
                   'messages': [{'ruleId': 'complexity', 'severity': 2}, {'ruleId': 'no-console', 'severity': 1}]}]
        stage, judged = self.lint(1, report)

        [call] = stage.calls_made()
        self.assertEqual(['-C', 'viewer', 'run', 'lint', '--no-inline-config', '--format', 'json', '--output-file',
                          str(stage.repository.output / 'eslint.json')], call)
        self.assertEqual([('viewer/src/app.ts', 2), ('viewer/src/app.ts', 1)],
                         [(row['path'], row['diagnostic']['severity']) for row in judged['typescript-lint']['findings']])
        self.assertEqual(1, judged.exit)

    def test_exit_2_or_a_failure_with_no_message_is_a_gap(self):
        """Job: contract: coverage-tools-statics.md, exit 2, even beside a readable report holding messages, or
        a lint failure with no message, is a gap"""
        messages = [{'filePath': '@ROOT@/viewer/src/app.ts', 'messages': [{'ruleId': 'complexity', 'severity': 2}]}]
        for name, exit, report in (('exit 2', 2, messages), ('no message', 1, [])):
            with self.subTest(name):
                _stage, judged = self.lint(exit, report)

                self.assertEqual(2, judged.exit)
                self.assertEqual([], judged['typescript-lint']['findings'])


if __name__ == '__main__':
    unittest.main()
