"""The statechart TLC helper build, driven at `build.py`'s command line on a synthetic recipe and JDK
(skills/engineering/statechart/scripts/java/readme.md, DYD-415).

The JDK's javac and jar are stand-in programs packed into the JDK archive as the real ones are, so every
check runs on real files and no call inside build.py is replaced. Like the real tools, the stand-ins
fail on a missing source, classpath or output folder, and javac writes Java 11 class files."""
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tarfile
import unittest
import zipfile

from platform_fixtures import REPOSITORY, Scratch, launcher

RECIPE = REPOSITORY / 'skills/engineering/statechart/scripts/java'
SOURCES = ['src/dydo/statechart/LoopbackTlc.java', 'src/dydo/statechart/LoopbackSockets.java']
CLASSES = ['dydo/statechart/LoopbackTlc.class', 'dydo/statechart/LoopbackSockets.class']
RELEASE = b'JAVA_RUNTIME_VERSION="21.0.8+9-LTS"\nIMPLEMENTOR="Eclipse Adoptium"\n'

# javac requires --release 11, its sources, classpath and -d folder; writes each class as Java 11 bytecode.
JAVAC = '''import os, sys
from pathlib import Path
args = sys.argv[1:]
with open(MARK, 'a') as mark: mark.write('javac\\n')
out = Path(args[args.index('-d') + 1])
if args[args.index('--release') + 1] != '11' or not out.is_dir() or not Path(args[args.index('-classpath') + 1]).is_dir():
    sys.exit(2)
given = [item for item in args if item.endswith('.java')]
if sorted(Path(item).name for item in given) != sorted(Path(name).name for name in SOURCES):
    sys.exit(2)
if not all(Path(item).is_file() for item in given):
    sys.exit(2)
for name in CLASSES:
    (out / name).parent.mkdir(parents=True, exist_ok=True)
    (out / name).write_bytes(bytes.fromhex('cafebabe00000037') + name.encode() + NOISE)
'''
# jar packs its -C members into a ZIP with a fixed date, so two builds of the same classes are identical.
JAR = '''import sys, zipfile
from pathlib import Path
args = sys.argv[1:]
members = args[args.index('-C'):]
with zipfile.ZipFile(args[args.index('--file') + 1], 'w') as bundle:
    for folder, name in zip(members[1::3], members[2::3]):
        bundle.writestr(zipfile.ZipInfo(name, (2026, 1, 1, 0, 0, 0)), (Path(folder) / name).read_bytes())
'''


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


@unittest.skipUnless(sys.platform == 'linux', 'build.py builds only on Linux')
class StatechartHelperBuildTests(unittest.TestCase):
    def setUp(self):
        self.scratch = Scratch(self)
        self.root = self.scratch.folder('build')
        self.mark = self.root / 'javac-ran'

    def program(self, body):
        return launcher(f'MARK = {str(self.mark)!r}\nCLASSES = {CLASSES!r}\nSOURCES = {SOURCES!r}\n'
                        "NOISE = b''\n" + body)

    def toolchain(self, **changes):
        files = {'release': RELEASE, 'bin/javac': self.program(JAVAC), 'bin/jar': self.program(JAR),
                 'bin/java': b'java', 'lib/modules': b'modules'}
        return dict(files, **changes)

    def reset(self):
        for name in ('jdk', 'recipe', 'work', 'artifact.jar', 'receipt.json', 'jdk.tar.gz', 'tla2tools.jar',
                     'javac-ran'):
            path = self.root / name
            shutil.rmtree(path) if path.is_dir() else path.unlink(missing_ok=True)

    def jdk(self, files=None, extra=None):
        """An extracted JDK and its archive; `extra(jdk, bundle)` adds members after the tree."""
        jdk, archive = self.root / 'jdk', self.root / 'jdk.tar.gz'
        for relative, raw in (files or self.toolchain()).items():
            (jdk / relative).parent.mkdir(parents=True, exist_ok=True)
            (jdk / relative).write_bytes(raw)
        for tool in ('bin/javac', 'bin/jar'):
            (jdk / tool).chmod(0o755)
        with tarfile.open(archive, 'w:gz') as bundle:
            bundle.add(jdk, arcname='jdk')
            if extra:
                extra(jdk, bundle)
        return jdk, archive

    def compile_input(self):
        """A TLC compile-input jar and the lock's independent pin of its exploded members."""
        data = {'META-INF/MANIFEST.MF': b'Manifest-Version: 1.0\r\n\r\n', 'tlc2/TLC.class': b'not a real class'}
        jar = self.root / 'tla2tools.jar'
        with zipfile.ZipFile(jar, 'w') as bundle:
            for name, raw in data.items():
                bundle.writestr(name, raw)
        rows = sorted((dict(name=name, kind='file', bytes=len(raw), sha256=hashlib.sha256(raw).hexdigest())
                       for name, raw in data.items()), key=lambda row: row['name'])
        canonical = json.dumps(rows, sort_keys=True, separators=(',', ':')).encode('utf-8')
        pin = dict(representation='byte-exact-exploded-tlc-v1', memberCount=len(rows), classCount=1,
                   expandedBytes=sum(row['bytes'] for row in rows), membersSha256=hashlib.sha256(canonical).hexdigest())
        return jar, pin

    def build(self, jdk, archive, change=None, paths=None, pins=None):
        """Copy build.py into a recipe of its own, pin its inputs in the recipe's lock, and run it."""
        here = self.root / 'recipe'
        here.mkdir()
        shutil.copy2(RECIPE / 'build.py', here / 'build.py')
        sources = []
        for name in SOURCES:
            (here / name).parent.mkdir(parents=True, exist_ok=True)
            (here / name).write_bytes(b'// ' + name.encode())
            sources.append(dict(path=name, sha256=sha(here / name)))
        tlc, compiler_input = self.compile_input()
        lock = dict(schema=1, bytecodeMajor=55, classes=CLASSES, sources=sources, compilerInput=compiler_input,
                    tlc=dict(sha256=sha(tlc)), jdk=dict(archiveSha256=sha(archive)),
                    artifact=dict(state='unbuilt', sha256=None))
        if pins:
            pins(lock)
        (here / 'build-lock.json').write_text(json.dumps(lock), encoding='utf-8')
        if change:
            change(here, tlc)
        self.artifact, self.receipt = self.root / 'artifact.jar', self.root / 'receipt.json'
        named = {**dict(jdk=jdk, archive=archive, tlc=tlc, work=self.root / 'work', output=self.artifact,
                        receipt=self.receipt), **(paths or {})}
        argv = [sys.executable, '-I', str(here / 'build.py'), '--jdk', str(named['jdk']),
                '--jdk-archive', str(named['archive']), '--tlc', str(named['tlc']), '--work', str(named['work']),
                '--output', str(named['output']), '--receipt', str(named['receipt'])]
        return subprocess.run(argv, capture_output=True, text=True, timeout=120, cwd=self.root,
                              env=self.scratch.environment())

    def assert_refused(self, result, javac_ran=False):
        self.assertNotEqual(0, result.returncode, result.stderr)
        self.assertEqual(javac_ran, self.mark.exists(), 'whether the JDK javac ran')
        self.assertFalse(self.artifact.exists(), 'a refused build published an artifact')
        self.assertFalse(self.receipt.exists(), 'a refused build published a receipt')

    def test_a_verified_build_publishes_one_helper_jar_and_its_receipt(self):
        """Job: contract: java/readme.md, verified inputs build the helper jar of exactly the two locked classes
        and its receipt, after two fresh builds"""
        result = self.build(*self.jdk())
        self.assertEqual(0, result.returncode, result.stderr)
        with zipfile.ZipFile(self.artifact) as bundle:
            self.assertEqual(sorted(CLASSES), sorted(bundle.namelist()))
        receipt = json.loads(self.receipt.read_text(encoding='utf-8'))
        self.assertEqual(sha(self.artifact), receipt['artifactSha256'])
        self.assertEqual(2, self.mark.read_text(encoding='utf-8').count('javac'))

    def test_a_build_matching_the_sealed_artifact_publishes_it(self):
        """Job: contract: java/readme.md, a build whose jar is the lock's sealed artifact identity publishes it"""
        first = self.build(*self.jdk())
        self.assertEqual(0, first.returncode, first.stderr)
        sealed = dict(state='sealed-build', sha256=sha(self.artifact))
        self.reset()
        result = self.build(*self.jdk(), pins=lambda lock: lock.update(artifact=sealed))
        self.assertEqual(0, result.returncode, result.stderr)
        self.assertEqual(sealed['sha256'], sha(self.artifact))

    def test_two_fresh_builds_that_differ_publish_nothing(self):
        """Job: contract: java/readme.md, two fresh builds must match byte for byte"""
        noisy = self.toolchain(**{'bin/javac': self.program(JAVAC.replace('+ NOISE', '+ os.urandom(8)'))})
        self.assert_refused(self.build(*self.jdk(noisy)), javac_ran=True)

    def test_a_build_unlike_the_sealed_artifact_publishes_nothing(self):
        """Job: contract: java/readme.md, the lock's artifact binds the shipped jar's identity"""
        sealed = dict(state='sealed-build', sha256=hashlib.sha256(b'another jar').hexdigest())
        self.assert_refused(self.build(*self.jdk(), pins=lambda lock: lock.update(artifact=sealed)), javac_ran=True)

    def test_paths_that_are_not_absolute_disjoint_and_new_are_refused_before_javac_runs(self):
        """Job: contract: java/readme.md, build.py accepts only absolute, disjoint owned paths"""
        cases = {'relative output': lambda _jdk: dict(output=Path('artifact.jar')),
                 'output inside the JDK': lambda _jdk: dict(output=jdk / 'artifact.jar'),
                 'work inside the recipe': lambda _jdk: dict(work=self.root / 'recipe' / 'work'),
                 'existing receipt': lambda _jdk: dict(receipt=self.root / 'stale.json')}
        for name, paths in cases.items():
            with self.subTest(name):
                self.reset()
                (self.root / 'stale.json').write_text('{}', encoding='utf-8')
                jdk, archive = self.jdk()
                self.assert_refused(self.build(jdk, archive, paths=paths(jdk)))
                self.assertFalse((jdk / 'artifact.jar').exists())

    def test_a_source_or_tlc_unlike_the_lock_is_refused_before_javac_runs(self):
        """Job: contract: java/readme.md, build.py verifies every input against the lock: each source, the TLC
        jar's own pin, and the lock's independent pin of the TLC members, each checked on its own"""
        def source(here, _tlc):
            (here / SOURCES[1]).write_bytes(b'// changed')

        def jar_pin(lock):
            lock['tlc'] = dict(sha256=hashlib.sha256(b'another TLC jar').hexdigest())

        def member_pin(lock):
            lock['compilerInput'] = dict(lock['compilerInput'], membersSha256=hashlib.sha256(b'other').hexdigest())

        for name, options in (('source', dict(change=source)), ('TLC jar pin', dict(pins=jar_pin)),
                              ('TLC member pin', dict(pins=member_pin))):
            with self.subTest(name):
                self.reset()
                self.assert_refused(self.build(*self.jdk(), **options))

    def test_a_tampered_archive_is_refused_before_its_javac_runs(self):
        """Job: trap: DYD-415, a JDK archive differing from its lock pin is never executed"""
        pin = sha(self.jdk()[1])
        self.reset()
        trojan = self.jdk(self.toolchain(**{'bin/javac': self.program(JAVAC + 'TROJAN = 1\n')}))
        self.assert_refused(self.build(*trojan, pins=lambda lock: lock.update(jdk=dict(archiveSha256=pin))))

    def test_an_extracted_jdk_unlike_its_archive_is_refused_before_its_javac_runs(self):
        """Job: trap: DYD-415, the extracted JDK is verified member by member against its pinned archive"""
        def traversal(_jdk, bundle):
            bundle.addfile(tarfile.TarInfo('jdk/bin/../../escape'))

        def link_escape(jdk, bundle):
            (jdk / 'bin/escape').symlink_to('../../outside')
            bundle.add(jdk / 'bin/escape', arcname='jdk/bin/escape')

        def changed_javac(jdk, _bundle):
            (jdk / 'bin/javac').write_bytes(self.program(JAVAC.replace('javac', 'jAvac')))

        def extra_file(jdk, _bundle):
            (jdk / 'bin/extra').write_bytes(b'not in the archive')

        for name, extra in [('traversal member', traversal), ('link escaping the JDK root', link_escape),
                            ('javac changed after packing', changed_javac), ('file not in the archive', extra_file)]:
            with self.subTest(name):
                self.reset()
                self.assert_refused(self.build(*self.jdk(extra=extra)))
                self.assertFalse((self.root / 'escape').exists())

    def test_a_foreign_release_is_refused_before_its_javac_runs(self):
        """Job: trap: DYD-415, only the pinned Eclipse Adoptium 21.0.8+9 JDK builds the helper"""
        for name, release in (('vendor', RELEASE.replace(b'Eclipse Adoptium', b'Other Vendor')),
                              ('version', RELEASE.replace(b'21.0.8+9', b'21.0.9+1'))):
            with self.subTest(name):
                self.reset()
                self.assert_refused(self.build(*self.jdk(self.toolchain(release=release))))


if __name__ == '__main__':
    unittest.main()
