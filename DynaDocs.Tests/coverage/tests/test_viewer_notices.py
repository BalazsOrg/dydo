"""Every package the `dydo map` viewer bundles is named in a notice that ships with dydo."""
import re
import unittest

from workflow_fixtures import ROOT

NAMED = r"'?((?:@[^/'\s]+/)?[^@'\s:]+)"


def section(text, name, indent):
    """The lines of a block of the lock file, without its first line."""
    found = re.search(rf"^{indent}{re.escape(name)}:\n((?:{indent}[ ]+.*\n|\n)*)", text, re.M)
    return found[1] if found else ""


def depends(text, line):
    """What the dependency blocks of an importer or a package name; optional ones ship like the others."""
    return [name for kind in ("dependencies", "optionalDependencies") for name in re.findall(line, section(text, kind, "    "), re.M)]


def bundled(lock):
    """The packages the viewer's own dependencies reach. Those of @types hold declarations only, so none of them ships."""
    needs = {}
    for entry in re.finditer(rf"^  {NAMED}@.*?:(?: {{}})?\n((?:    .*\n)*)", section(lock, "snapshots", ""), re.M):
        needs.setdefault(entry[1], set()).update(depends(entry[2], rf"^      {NAMED}'?: "))
    found, open_ones = set(), depends(section(lock, "importers", ""), rf"^      {NAMED}'?:$")
    while open_ones:
        name = open_ones.pop()
        if name not in found and not name.startswith("@types/"):
            found.add(name)
            open_ones += needs[name]
    return found


def without_notice(packages, notices):
    """A viewer notice says in its opening paragraph which packages it covers."""
    openings = " ".join(part for text in notices for part in text.split("\n\n") if "viewer/pnpm-lock.yaml" in part)
    return {name for name in packages if not re.search(rf"(?<![\w@/-]){re.escape(name)}(?![\w/-])", openings)}


class ViewerNoticeTests(unittest.TestCase):
    def setUp(self):
        self.lock = (ROOT / "viewer/pnpm-lock.yaml").read_text(encoding="utf-8")
        self.notices = {path.name: path.read_text(encoding="utf-8") for path in (ROOT / "third-party-notices").glob("*.md")}

    def test_every_bundled_package_has_a_notice(self):
        """Job: contract: DYD-4613, a dependency of the viewer ships with its notice."""
        packages = bundled(self.lock)
        self.assertLessEqual({"react", "scheduler", "@xyflow/system", "d3-ease", "elkjs", "zustand"}, packages)
        self.assertEqual(set(), without_notice(packages, self.notices.values()))

    def test_a_package_without_a_notice_is_found(self):
        """Job: trap: DYD-4613, a new dependency, also one that another package brings, could ship without a notice."""
        lock = self.lock.replace("      classcat: 5.0.5\n", "      classcat: 5.0.5\n      '@new/deep': 1.0.0\n", 1).replace(
            "\nsnapshots:\n", "\nsnapshots:\n\n  '@new/deep@1.0.0':\n    optionalDependencies:\n      react-new: 2.0.0\n\n  react-new@2.0.0: {}\n", 1)
        self.assertEqual({"@new/deep", "react-new"}, without_notice(bundled(lock), self.notices.values()))
        rest = [text for name, text in self.notices.items() if name != "d3.md"]
        self.assertIn("d3-ease", without_notice(bundled(self.lock), rest))


if __name__ == "__main__":
    unittest.main()
