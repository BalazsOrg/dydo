"""Check that every version a release publishes under is the same one, before anything is published.

Usage: python release_pins.py --repository OWNER/NAME [--tag vX.Y.Z]

Without --tag, as on a rehearsal, the pins must agree with each other. With it, each must also be the tag's
version. It reads files only: dydo.json is the maintainer's, so a difference there is reported, never repaired.
"""
import argparse
import json
import re
import sys
from pathlib import Path
from xml.etree import ElementTree

ROOT = Path(__file__).resolve().parents[2]
PROJECT = "DynaDocs.csproj"
ANALYZERS = "lint/Dydo.Analyzers/Dydo.Analyzers.csproj"
NOTES = re.compile(r"/blob/v([^/]+)/(\S+)")
JSON_PINS = {"npm/package.json": "version", "lint/eslint-plugin-dydo/package.json": "version",
             "Resources/Statechart/payload.json": "release", "dydo.json": "dydoVersion"}
NPM_PACKAGES = ("npm/package.json", "lint/eslint-plugin-dydo/package.json")


def element(root, path, name):
    """The project's own property. An element of that name may stand elsewhere too, as the version of .NET it asks for."""
    found = ElementTree.fromstring((root / path).read_bytes()).findall(f"PropertyGroup/{name}")
    return (found[0].text or "").strip() if len(found) == 1 else None


def read_json(root, path):
    return json.loads((root / path).read_text(encoding="utf-8-sig"))


def notes_link(root):
    """The version and the page that the NuGet release notes link names."""
    link = NOTES.search(element(root, PROJECT, "PackageReleaseNotes") or "")
    return link.groups() if link else (None, None)


def pins(root):
    return {f"{PROJECT} Version": element(root, PROJECT, "Version"),
            f"{PROJECT} InformationalVersion": element(root, PROJECT, "InformationalVersion"),
            f"{PROJECT} PackageReleaseNotes": notes_link(root)[0],
            f"{ANALYZERS} Version": element(root, ANALYZERS, "Version"),
            **{f"{path} {key}": read_json(root, path).get(key) for path, key in JSON_PINS.items()}}


def problems(root, repository, tag=None):
    found = pins(root)
    expected = tag.removeprefix("v") if tag else found[f"{PROJECT} Version"]
    wrong = []
    if not re.fullmatch(r"\d+\.\d+\.\d+", expected or "") or tag not in (None, f"v{expected}"):
        wrong.append(f"no release version: {tag or expected!r}")
    wrong.extend(f"{name} is {value!r}, not {expected!r}" for name, value in found.items() if value != expected)
    page = notes_link(root)[1]
    if not page or not (root / page).is_file():
        wrong.append(f"the release notes page is not in the tree: {page}")
    elif not re.match(rf"dydo-{str(expected).replace('.', '-')}[-.]", Path(page).name):
        wrong.append(f"the release notes page is another version's: {page}")
    url = f"git+https://github.com/{repository}.git"
    for path in NPM_PACKAGES:
        actual = read_json(root, path).get("repository", {}).get("url")
        if actual != url:
            wrong.append(f"{path} repository.url is {actual!r}; npm publishes only from {url!r}")
    return wrong


def main(argv=None, root=ROOT):
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--repository", required=True)
    parser.add_argument("--tag")
    args = parser.parse_args(argv)
    wrong = problems(root, args.repository, args.tag)
    print(*(f"{value} {name}" for name, value in pins(root).items()), sep="\n")
    print(*(f"WRONG: {line}" for line in wrong), sep="\n")
    return int(bool(wrong))


if __name__ == "__main__":
    sys.exit(main())
