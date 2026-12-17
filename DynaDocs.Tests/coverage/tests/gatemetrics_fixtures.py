"""The GateMetrics producer and one compiled fixture project, built once per test process (DYD-3403).

Every dotnet child gets an environment built from nothing but the runner's PATH, DOTNET_ROOT and NuGet
package folder: a scratch HOME, CLI home and TMPDIR, no telemetry, no reused build nodes, and restore
sources set to an empty folder, so a package missing from the local cache fails instead of downloading.
The producer builds from the repository's own sources into a private artifacts folder, so its in-place
`metrics/bin` and `metrics/obj` are never written. Each fixture root carries empty Directory.Build files and
a NuGet.Config that clears every source, so nothing above the temp folder reaches its build."""
import atexit
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

TOOLS = Path(__file__).resolve().parents[1]
if str(TOOLS) not in sys.path:
    sys.path.insert(0, str(TOOLS))
PACKAGES = Path(os.environ.get('NUGET_PACKAGES') or Path.home() / '.nuget/packages')
TEST_SDK = 'microsoft.net.test.sdk/18.0.1'
PROJECT = ('<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework>'
           '<Nullable>disable</Nullable><TreatWarningsAsErrors>false</TreatWarningsAsErrors>{properties}'
           '</PropertyGroup><ItemGroup>{items}</ItemGroup></Project>')
_STATE = {}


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
        for name in ('home', 'tmp', 'empty-feed'):
            (base / name).mkdir()
        _STATE['base'] = base
    return _STATE['base']


def environment():
    base = _scratch()
    env = {'PATH': os.environ.get('PATH', ''), 'HOME': str(base / 'home'), 'DOTNET_CLI_HOME': str(base / 'home'),
           'TMPDIR': str(base / 'tmp'), 'LANG': 'C.UTF-8', 'NUGET_PACKAGES': str(PACKAGES),
           'DOTNET_NOLOGO': '1', 'DOTNET_CLI_TELEMETRY_OPTOUT': '1', 'DOTNET_SKIP_FIRST_TIME_EXPERIENCE': '1',
           'MSBUILDDISABLENODEREUSE': '1', 'DOTNET_CLI_USE_MSBUILD_SERVER': '0', 'UseSharedCompilation': 'false'}
    if os.environ.get('DOTNET_ROOT'):
        env['DOTNET_ROOT'] = os.environ['DOTNET_ROOT']
    return env


def dotnet(*args, stdin=None, cwd=None):
    return subprocess.run(['dotnet', *map(str, args)], input=stdin, cwd=cwd, env=environment(),
                          capture_output=True, text=True, timeout=600)


def _offline():
    return [f'-p:RestoreSources={_scratch() / "empty-feed"}', '-p:NuGetAudit=false']


def producer():
    """The built producer's DLL; built once per process from the repository's metrics sources."""
    if 'producer' not in _STATE:
        artifacts = _scratch() / 'producer'
        build = dotnet('build', TOOLS / 'metrics/GateMetrics.csproj', '-c', 'Release', '--artifacts-path', artifacts,
                       '-p:RunAnalyzers=false', '-p:RestoreLockedMode=true', *_offline(), '--verbosity', 'quiet')
        if build.returncode:
            raise RuntimeError('GateMetrics build failed:\n' + build.stdout + build.stderr)
        [dll] = artifacts.glob('bin/GateMetrics/release*/GateMetrics.dll')
        _STATE['producer'] = dll
    return _STATE['producer']


def run(*args, stdin=None, dll=None):
    """The producer's exit, stdout and stderr for `args`."""
    return dotnet(dll or producer(), *args, stdin=stdin)


def measure(source):
    """`--syntax` facts of `source`; the producer must accept it."""
    result = run('--syntax', stdin=source)
    if result.returncode:
        raise AssertionError(result.stderr)
    return json.loads(result.stdout)['methods']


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


def build(project, restore_only=False):
    result = dotnet('restore' if restore_only else 'build', project, *_offline(), '--verbosity', 'quiet')
    if result.returncode:
        raise RuntimeError(f'fixture {"restore" if restore_only else "build"} failed:\n' + result.stdout + result.stderr)


def built(name, sources, items='', after_build=None):
    """A fixture project of explicit compile items, built once per process, and its `--assembly` run.
    `after_build(root)` runs between the build and the measurement."""
    key = 'built:' + name
    if key not in _STATE:
        root = project_root(name)
        project = write_project(root, items=items, sources=sources,
                                properties='<EnableDefaultCompileItems>false</EnableDefaultCompileItems>')
        build(project)
        if after_build:
            after_build(root)
        assembly = root / 'bin/Debug/net10.0/Subject.dll'
        _STATE[key] = {'root': root, 'project': project, 'assembly': assembly,
                       'run': run('--assembly', assembly, '--root', root, '--project', project)}
    return _STATE[key]


def compiled():
    """The one compiled fixture project, with its `--project` and `--assembly` facts."""
    if 'compiled' not in _STATE:
        from gatemetrics_sources import SOURCES
        root = project_root('subject')
        project = write_project(root, items='<Compile Include="obj/Gen.cs" />'
                                f'<PackageReference Include="Microsoft.NET.Test.Sdk" Version="{TEST_SDK.split("/")[1]}" />',
                                sources=SOURCES)
        build(project)
        assembly = root / 'bin/Debug/net10.0/Subject.dll'
        source, emitted = run('--project', project, '--root', root), run('--assembly', assembly, '--root', root,
                                                                         '--project', project)
        for result in (source, emitted):
            if result.returncode:
                raise RuntimeError(result.stderr)
        _STATE['compiled'] = {'root': root, 'project': project, 'assembly': assembly,
                              'source': json.loads(source.stdout), 'emitted': json.loads(emitted.stdout)}
    return _STATE['compiled']
