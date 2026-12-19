import os
from pathlib import Path
import tempfile


def case_directory(prefix=None):
    """Choose one parent without gettempdir() probing candidates with a file write."""
    offered = os.getenv('TMPDIR') or os.getenv('TEMP') or os.getenv('TMP') or tempfile.tempdir
    if not offered:
        offered = Path.home() / 'AppData/Local/Temp' if os.name == 'nt' else '/tmp'
    parent = Path(os.fsdecode(offered)).resolve(strict=True)
    if parent == parent.parent:
        raise RuntimeError(f'the temp folder resolves to the filesystem root {parent}; '
                           'run the tests with a TMPDIR that is a real folder')
    return tempfile.TemporaryDirectory(prefix=prefix, dir=parent)
