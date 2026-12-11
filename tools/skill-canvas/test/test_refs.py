"""Reference detection keeps the prototype's four rules, on a fixture library."""
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from skillcanvas import collect, refs  # noqa: E402
from skillcanvas.sources import Library, Tree  # noqa: E402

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
    lib = Library("fixture", "fixture", "fixture", "0" * 40, principle_rule=principle_rule)
    base, nodes, skills = collect.collect(lib, Tree(dict(FILES)))
    edges, _, missing = refs.resolve(lib, base, nodes, skills)
    short = lambda nid: nodes[nid]["name"]  # noqa: E731
    return {(short(e["source"]), short(e["target"])): e["kinds"] for e in edges}, missing, nodes


class ReferenceDetectionTests(unittest.TestCase):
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


ROOT_TEXT = "See [alpha](skills/alpha/SKILL.md) and [the docs](docs/index.md). Load `beta`, then **gamma**.\n"


def root_nodes(files, links=None):
    lib = Library("fixture", "fixture", "fixture", "0" * 40)
    base, nodes, skills = collect.collect(lib, Tree({**FILES, **files}, links or {}))
    edges, unresolved, _ = refs.resolve(lib, base, nodes, skills)
    return {nid: n for nid, n in nodes.items() if n["kind"] == "root"}, edges, unresolved


class RootContextFileTests(unittest.TestCase):
    def test_agents_md_is_a_root_node_whose_references_follow_the_same_rules(self):
        roots, edges, unresolved = root_nodes({"AGENTS.md": ROOT_TEXT})
        self.assertEqual(["AGENTS.md"], list(roots))
        out = {e["target"]: e["kinds"] for e in edges if e["source"] == "AGENTS.md"}
        self.assertEqual({"skills/alpha/SKILL.md": {"link"}, "skills/beta/SKILL.md": {"mention"},
                          "skills/gamma/SKILL.md": {"bold"}}, out)
        self.assertIn(("AGENTS.md", "docs/index.md"), unresolved)

    def test_agents_md_and_claude_md_are_both_drawn_when_both_exist(self):
        roots, _, _ = root_nodes({"AGENTS.md": ROOT_TEXT, "CLAUDE.md": "Claude.\n"})
        self.assertEqual({"AGENTS.md", "CLAUDE.md"}, set(roots))

    def test_a_symlink_from_one_root_context_file_to_the_other_is_drawn_once(self):
        roots, _, _ = root_nodes({"CLAUDE.md": ROOT_TEXT}, {"AGENTS.md": "CLAUDE.md"})
        self.assertEqual(["CLAUDE.md"], list(roots))
        self.assertIn("AGENTS.md is a symlink", roots["CLAUDE.md"]["fm"]["description"])

    def test_a_reference_to_the_symlinked_root_context_file_reaches_its_target(self):
        _, edges, unresolved = root_nodes({"CLAUDE.md": "Claude.\n", "skills/beta/SKILL.md": "---\nname: beta\n---\nSee AGENTS.md.\n"},
                                          {"AGENTS.md": "CLAUDE.md"})
        self.assertIn(("skills/beta/SKILL.md", "CLAUDE.md"), {(e["source"], e["target"]) for e in edges})
        self.assertNotIn(("skills/beta/SKILL.md", "AGENTS.md"), unresolved)

    def test_any_symlinked_alias_of_a_collected_file_resolves_to_its_target(self):
        files = {"skills/beta/SKILL.md": "---\nname: beta\n---\nRead [it](../alpha/resources/alias.md) and "
                                         "[that](../alpha/resources/again.md).\n"}
        links = {"skills/alpha/resources/alias.md": "guide.md", "skills/alpha/resources/again.md": "alias.md",
                 "skills/alpha/resources/loop.md": "loop.md", "skills/alpha/resources/out.md": "../../../README.md"}
        _, edges, unresolved = root_nodes(files, links)
        self.assertIn(("skills/beta/SKILL.md", "skills/alpha/resources/guide.md"), {(e["source"], e["target"]) for e in edges})
        self.assertEqual([], [u for u in unresolved if u[0] == "skills/beta/SKILL.md"])

    def test_a_bare_root_name_reaches_the_root_node_from_a_library_kept_in_a_subfolder(self):
        lib = Library("fixture", "fixture", "fixture", "0" * 40, sub="pkg")
        tree = Tree({"pkg/skills/beta/SKILL.md": "---\nname: beta\n---\nSee AGENTS.md and ./CLAUDE.md.\n",
                     "AGENTS.md": "Agents.\n", "CLAUDE.md": "Claude.\n"})
        base, nodes, skills = collect.collect(lib, tree)
        edges, unresolved, _ = refs.resolve(lib, base, nodes, skills)
        self.assertEqual({("skills/beta/SKILL.md", "AGENTS.md"), ("skills/beta/SKILL.md", "CLAUDE.md")},
                         {(e["source"], e["target"]) for e in edges})
        self.assertEqual([], unresolved)

    def test_a_bare_root_name_reaches_the_root_node_past_a_nested_file_of_that_name(self):
        nested = "skills/alpha/AGENTS.md"
        cases = {"a bare name": ("alpha", "See AGENTS.md first.", "AGENTS.md"),
                 "a ./ path": ("alpha", "See ./AGENTS.md first.", nested),
                 "a markdown link": ("alpha", "See [it](AGENTS.md) first.", nested),
                 "a ../ path": ("beta", "See ../alpha/AGENTS.md first.", nested)}
        for why, (skill, text, want) in cases.items():
            with self.subTest(why):
                src = f"skills/{skill}/SKILL.md"
                _, edges, _ = root_nodes({"AGENTS.md": "Agents.\n", nested: "Nested.\n", src: f"---\nname: {skill}\n---\n{text}\n"})
                self.assertEqual({want}, {e["target"] for e in edges if e["source"] == src and e["target"] in ("AGENTS.md", nested)})

    def test_a_library_without_one_has_no_root_node(self):
        roots, _, _ = root_nodes({})
        self.assertEqual({}, roots)


if __name__ == "__main__":
    unittest.main()
