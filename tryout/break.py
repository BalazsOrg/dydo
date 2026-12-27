"""DYD-4871, throwaway. break.py <folder> alpine|archive: one fault in the downloaded copies, as the review planted them.
alpine: dydo.linux-musl-x64's dydo.dll says it is for arm64 alone. archive: the program in this system's archive is cut in half."""
import io
import sys
import tarfile
import zipfile
from pathlib import Path

folder, fault = Path(sys.argv[1]), sys.argv[2]


def arm64_only(data):
    data, at = bytearray(data), int.from_bytes(data[60:64], "little")
    data[at + 4:at + 6] = b"\x64\xaa"
    return bytes(data)


def half(data):
    return data[:len(data) // 2]


def rewrite(path, name, change):
    done = 0
    if path.suffix == ".gz":
        with tarfile.open(path) as old:
            files = [(entry, old.extractfile(entry).read() if entry.isfile() else b"") for entry in old.getmembers()]
        with tarfile.open(path, "w:gz") as new:
            for entry, data in files:
                if entry.name.endswith(name):
                    data, done = change(data), done + 1
                entry.size = len(data)
                new.addfile(entry, io.BytesIO(data))
    else:
        with zipfile.ZipFile(path) as old:
            files = [(name_, old.read(name_)) for name_ in old.namelist()]
        with zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as new:
            for name_, data in files:
                if name_.endswith(name):
                    data, done = change(data), done + 1
                new.writestr(name_, data)
    assert done == 1, (path, done)
    print("broken:", path.name, name)


if fault == "alpine":
    [package] = folder.glob("dydo.linux-musl-x64.*.nupkg")
    rewrite(package, "/dydo.dll", arm64_only)
else:
    [archive] = [path for path in folder.iterdir() if path.name.startswith("dydo-")]
    rewrite(archive, "dydo.exe" if archive.suffix == ".zip" else "/dydo", half)
