"""Reference detection keeps the prototype's four rules, on a fixture library written to a temp dir."""
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from skillcanvas import collect, refs  # noqa: E402
from skillcanvas.sources import Library  # noqa: E402

FILES = {
    "skills/alpha/SKILL.md": "---\nname: alpha\ndescription: >\n  First skill.\n---\n"
                             "Read [the guide](resources/guide.md). Then run /beta now. **gamma** matters; **Not A Skill** does not.\n",
    "skills/alpha/resources/guide.md": "Back to `alpha`.\n",
    "skills/beta/SKILL.md": "---\nname: beta\n---\nBeta.\n",
    "skills/gamma/SKILL.md": "---\nname: gamma\n---\nGamma.\n",
    "skills/delta/SKILL.md": "---\nname: delta\n---\nRun the **Ship It** playbook.\n",
    "skills/poteto-mode/SKILL.md": "---\nname: poteto-mode\n---\n## Principles\n- **Keep it small.**\n"
                                   "- **Fold Once** (**principle-fold-once**)\n\n## Playbooks\nThey live below.\nShip It, Look Back.\n",
    "skills/poteto-mode/playbooks/ship-it.md": "Ship.\n",
    "skills/poteto-mode/playbooks/look-back.md": "Look.\n",
    "skills/principle-keep-it-small/SKILL.md": "---\nname: principle-keep-it-small\n---\nSmall.\n",
    "skills/principle-fold-once/SKILL.md": "---\nname: principle-fold-once\n---\nFold.\n",
    "skills/principle-orphan/SKILL.md": "---\nname: principle-orphan\n---\nNobody names me.\n",
}


def graph(principle_rule):
    with tempfile.TemporaryDirectory() as root:
        for rel, text in FILES.items():
            (Path(root) / rel).parent.mkdir(parents=True, exist_ok=True)
            (Path(root) / rel).write_text(text, encoding="utf-8")
        lib = Library("fixture", "fixture", "fixture", "0" * 40, principle_rule=principle_rule)
        base, nodes, skills = collect.collect(lib, root)
        edges, _, missing = refs.resolve(lib, base, nodes, skills)
    short = lambda nid: nodes[nid]["name"]  # noqa: E731
    return {(short(e["source"]), short(e["target"])): e["kinds"] for e in edges}, missing, nodes


class ReferenceDetection(unittest.TestCase):
    def test_markdown_link_to_a_resource(self):
        edges, _, _ = graph(False)
        self.assertIn("link", edges[("alpha", "alpha / resources/guide.md")])

    def test_slash_and_backtick_mentions_of_a_real_skill(self):
        edges, _, _ = graph(False)
        self.assertIn("mention", edges[("alpha", "beta")])
        self.assertIn("mention", edges[("alpha / resources/guide.md", "alpha")])

    def test_bold_name_links_only_a_real_skill_in_the_library(self):
        edges, _, _ = graph(False)
        self.assertIn("bold", edges[("alpha", "gamma")])
        self.assertEqual({"alpha / resources/guide.md", "beta", "gamma"}, {t for s, t in edges if s == "alpha"})

    def test_pstack_principle_rule_maps_entries_and_playbooks(self):
        edges, missing, _ = graph(True)
        for target in ("principle-keep-it-small", "principle-fold-once",
                       "poteto-mode / playbooks/ship-it.md", "poteto-mode / playbooks/look-back.md"):
            self.assertIn("convention", edges[("poteto-mode", target)], target)
        self.assertIn("convention", edges[("delta", "poteto-mode / playbooks/ship-it.md")])
        self.assertEqual(["principle-orphan"], missing)

    def test_principle_rule_applies_only_where_the_library_declares_it(self):
        edges, missing, _ = graph(False)
        self.assertNotIn(("poteto-mode", "principle-keep-it-small"), edges)
        self.assertEqual([], missing)

    def test_folded_frontmatter_becomes_one_line(self):
        _, _, nodes = graph(False)
        self.assertEqual("First skill.", nodes["skills/alpha/SKILL.md"]["fm"]["description"])


if __name__ == "__main__":
    unittest.main()
