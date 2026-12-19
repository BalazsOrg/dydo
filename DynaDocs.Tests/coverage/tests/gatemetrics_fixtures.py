"""The GateMetrics producer and its compiled fixture projects, each built once per test process (DYD-3403).

Every dotnet child gets an environment built from nothing but the runner's PATH and DOTNET_ROOT: a scratch
HOME, CLI home and TMPDIR, no telemetry and no reused build nodes. The producer builds from the repository's
own sources into a private artifacts folder, restoring its locked packages from the runner's NuGet cache with
an empty folder as its only source, so it never downloads and `metrics/bin` and `metrics/obj` are never
written. Fixture projects restore only from a scratch feed into a scratch packages folder: their one package
is a fixture package packed here, so no fixture build reads or writes the runner's cache. Each fixture root
carries empty Directory.Build and Directory.Packages files and a NuGet.Config that clears every source, and
every build and restore passes -noAutoResponse, so no Directory.Build.rsp is read either: nothing above the
temp folder reaches a build. The rows run on Linux only (16 Dec ruling)."""
import atexit
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import unittest
import zipfile

TOOLS = Path(__file__).resolve().parents[1]
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))
RUNNER_PACKAGES = Path(os.environ.get('NUGET_PACKAGES') or Path.home() / '.nuget/packages')
FIXTURE_PACKAGE = 'dydo.fixture.source/1.0.0'
# The running SDK's own framework needs no reference-pack package, so no fixture restore reaches any cache.
PROJECT = ('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
           '<TargetFramework>net$(BundledNETCoreAppTargetFrameworkVersion)</TargetFramework>'
           '<Nullable>disable</Nullable><TreatWarningsAsErrors>false</TreatWarningsAsErrors>{properties}'
           '</PropertyGroup><ItemGroup>{items}</ItemGroup></Project>')
PACKAGE_REFERENCE = '<PackageReference Include="Dydo.Fixture.Source" Version="1.0.0" />'
_STATE = {}


def _missing_producer_package():
    """The first package the producer's lock pins that the runner's NuGet cache lacks, or None."""
    lock = json.loads((TOOLS / 'metrics/packages.lock.json').read_text(encoding='utf-8'))
    for packages in lock['dependencies'].values():
        for name, row in packages.items():
            if 'resolved' in row and not (RUNNER_PACKAGES / name.lower() / row['resolved'].lower()).is_dir():
                return f'{name} {row["resolved"]}'
    return None


def _producer_rows():
    """Each test class's decorator. The rows hold on Linux only (16 Dec ruling), and only where the runner's
    NuGet cache holds the producer's locked packages, since no row downloads; elsewhere each skips by name."""
    if sys.platform != 'linux':
        return unittest.skip('GateMetrics producer rows run on Linux only (16 Dec ruling)')
    missing = _missing_producer_package()
    if missing:
        return unittest.skip(f'the producer\'s locked package {missing} is not in the runner\'s NuGet cache '
                             f'({RUNNER_PACKAGES}); the rows restore offline')
    return unittest.skipIf(False, '')


PRODUCER_ROWS = _producer_rows()


def _scratch():
    if 'base' not in _STATE:
        temp = Path(tempfile.gettempdir()).resolve()
        if temp.parent == temp:  # checked before anything is allocated there
            raise RuntimeError(f'the temp folder resolves to the filesystem root {temp}')
        if any(char.isspace() or char in '"\'' for char in str(temp)):
            # The C# compiler's response file in a build's temp folder breaks on these (CS2011).
            raise RuntimeError(f'the temp folder {temp} holds whitespace or a quote, which C# builds cannot take; '
                               'run the tests with a TMPDIR without them')
        base = Path(tempfile.mkdtemp(prefix='dydo-gatemetrics-', dir=temp)).resolve()
        atexit.register(shutil.rmtree, base, True)
        for name in ('home', 'tmp', 'empty-feed', 'feed', 'packages'):
            (base / name).mkdir()
        _STATE['base'] = base
    return _STATE['base']


def fixture_packages():
    """The scratch packages folder fixture restores extract into."""
    return _scratch() / 'packages'


def environment(packages=None):
    base = _scratch()
    env = {'PATH': os.environ.get('PATH', ''), 'HOME': str(base / 'home'), 'DOTNET_CLI_HOME': str(base / 'home'),
           'TMPDIR': str(base / 'tmp'), 'LANG': 'C.UTF-8', 'NUGET_PACKAGES': str(packages or fixture_packages()),
           'DOTNET_NOLOGO': '1', 'DOTNET_CLI_TELEMETRY_OPTOUT': '1', 'DOTNET_SKIP_FIRST_TIME_EXPERIENCE': '1',
           'MSBUILDDISABLENODEREUSE': '1', 'DOTNET_CLI_USE_MSBUILD_SERVER': '0', 'UseSharedCompilation': 'false'}
    if os.environ.get('DOTNET_ROOT'):
        env['DOTNET_ROOT'] = os.environ['DOTNET_ROOT']
    return env


def dotnet(*args, stdin=None, packages=None):
    return subprocess.run(['dotnet', *map(str, args)], input=stdin, env=environment(packages),
                          capture_output=True, text=True, timeout=600)


def _once(key, make):
    """`make()` once per process; a failure is kept and raised again, so later rows fail with its cause."""
    if key not in _STATE:
        try:
            _STATE[key] = (make(), None)
        except Exception as error:  # every later row reports the first cause
            _STATE[key] = (None, error)
    value, error = _STATE[key]
    if error is not None:
        raise error
    return value


def producer():
    """The built producer's DLL, from the repository's metrics sources and the runner's locked packages."""
    def make():
        artifacts = _scratch() / 'producer'
        build = dotnet('build', TOOLS / 'metrics/GateMetrics.csproj', '-c', 'Release', '--artifacts-path', artifacts,
                       '-p:RunAnalyzers=false', '-p:RestoreLockedMode=true', '-p:NuGetAudit=false',
                       f'-p:RestoreSources={_scratch() / "empty-feed"}', '-noAutoResponse', '--verbosity', 'quiet',
                       packages=RUNNER_PACKAGES)
        if build.returncode:
            raise RuntimeError('GateMetrics build failed:\n' + build.stdout + build.stderr)
        [dll] = artifacts.glob('bin/GateMetrics/release*/GateMetrics.dll')
        return dll
    return _once('producer', make)


def run(*args, stdin=None, dll=None):
    """The producer's exit, stdout and stderr for `args`."""
    return dotnet(dll or producer(), *args, stdin=stdin)


def measure(source):
    """`--syntax` facts of `source`; the producer must accept it."""
    result = run('--syntax', stdin=source)
    if result.returncode:
        raise AssertionError(result.stderr)
    return json.loads(result.stdout)['methods']


def _fixture_feed():
    """The scratch feed holding the fixture package: a nuspec, a build target that compiles the package's own
    source into its consumer, and that source, as a NuGet package lays them out."""
    def make():
        package = _scratch() / 'feed' / 'Dydo.Fixture.Source.1.0.0.nupkg'
        with zipfile.ZipFile(package, 'w') as bundle:
            bundle.writestr('Dydo.Fixture.Source.nuspec',
                            '<?xml version="1.0" encoding="utf-8"?><package xmlns="http://schemas.microsoft.com/'
                            'packaging/2013/05/nuspec.xsd"><metadata><id>Dydo.Fixture.Source</id><version>1.0.0'
                            '</version><authors>dydo</authors><description>fixture</description></metadata></package>')
            bundle.writestr('build/Dydo.Fixture.Source.targets', '<Project><ItemGroup><Compile Include='
                            '"$(MSBuildThisFileDirectory)net8.0/Packaged.cs" /></ItemGroup></Project>')
            bundle.writestr('build/net8.0/Packaged.cs', 'public sealed class Packaged { public int Value() => 4; }')
        return package.parent
    return _once('feed', make)


def project_root(name, parent=None):
    """A fresh fixture root that no build file or NuGet config above it can reach: MSBuild's walk-up imports
    (Directory.Build.props and .targets, and NuGet's Directory.Packages.props) each stop at an empty file here."""
    root = (parent or _scratch()) / name
    root.mkdir()
    for build_file in ('Directory.Build.props', 'Directory.Build.targets', 'Directory.Packages.props'):
        (root / build_file).write_text('<Project />', encoding='utf-8')
    (root / 'NuGet.Config').write_text('<configuration><packageSources><clear /></packageSources></configuration>',
                                       encoding='utf-8')
    return root


def write_project(root, items='', properties='', sources=None):
    for relative, text in (sources or {}).items():
        (root / relative).parent.mkdir(parents=True, exist_ok=True)
        (root / relative).write_text(text, encoding='utf-8')
    project = root / 'Subject.csproj'
    project.write_text(PROJECT.format(items=items, properties=properties), encoding='utf-8')
    return project


def output_assembly(root):
    """The one Subject.dll a fixture's Debug build wrote, whatever framework the running SDK bundles."""
    [assembly] = (root / 'bin/Debug').glob('*/Subject.dll')
    return assembly


def build(project, restore_only=False):
    result = dotnet('restore' if restore_only else 'build', project, f'-p:RestoreSources={_fixture_feed()}',
                    '-p:NuGetAudit=false', '-noAutoResponse', '--verbosity', 'quiet')
    if result.returncode:
        raise RuntimeError(f'fixture {"restore" if restore_only else "build"} failed:\n' + result.stdout + result.stderr)


def built(name, sources, items='', after_build=None):
    """A fixture project of explicit compile items, built once per process, and its `--assembly` run.
    `after_build(root)` runs between the build and the measurement."""
    def make():
        root = project_root(name)
        project = write_project(root, items=items, sources=sources,
                                properties='<EnableDefaultCompileItems>false</EnableDefaultCompileItems>')
        build(project)
        if after_build:
            after_build(root)
        assembly = output_assembly(root)
        return {'root': root, 'project': project, 'assembly': assembly,
                'run': run('--assembly', assembly, '--root', root, '--project', project)}
    return _once('built:' + name, make)


def compiled():
    """The one compiled fixture project, with its `--project` and `--assembly` facts."""
    def make():
        from gatemetrics_sources import SOURCES
        root = project_root('subject')
        project = write_project(root, items='<Compile Include="obj/Gen.cs" />' + PACKAGE_REFERENCE, sources=SOURCES)
        build(project)
        assembly = output_assembly(root)
        source, emitted = run('--project', project, '--root', root), run('--assembly', assembly, '--root', root,
                                                                         '--project', project)
        for result in (source, emitted):
            if result.returncode:
                raise RuntimeError(result.stderr)
        return {'root': root, 'project': project, 'assembly': assembly,
                'source': json.loads(source.stdout), 'emitted': json.loads(emitted.stdout)}
    return _once('compiled', make)
