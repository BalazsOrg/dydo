"""Every user-only skill blocks Claude and Codex alike (DYD-2460).

The check lives in one test-only validator, skill_invocation.cjs, which the setup-skills Node tests
exercise case by case. The Node suite has no automatic CI route, and this Python suite does, so this
test drives the same validator on the real canonical tree: CI fails, with the validator's own message,
whenever a skill sets one invocation switch without the other."""
import subprocess
import tempfile
import unittest
from pathlib import Path

TOOLS = Path(__file__).resolve().parents[1]
ROOT = TOOLS.parents[1]
VALIDATOR = TOOLS / 'skill_invocation.cjs'


def _validate(skills):
    return subprocess.run(['node', str(VALIDATOR), str(skills)], capture_output=True, text=True,
                          encoding='utf-8', timeout=60)


class SkillInvocationTests(unittest.TestCase):

    def test_the_canonical_tree_pairs_every_invocation_switch(self):
        """Job: contract: DYD-2460 CI fails when a canonical skill sets one invocation switch without the
        other, and passes on the real tree"""
        run = _validate(ROOT / 'skills')

        self.assertEqual(0, run.returncode, run.stderr)

    def test_a_mismatch_in_either_direction_fails_with_each_skill_named(self):
        """Job: trap: DYD-1547 r1 B1, DYD-2510 a Claude-only skill and a Codex-only skill written as a
        commented flow mapping both passed CI; each now exits nonzero, named"""
        with tempfile.TemporaryDirectory() as folder:
            skills = Path(folder)
            claude = skills / 'productivity' / 'bro'
            codex = skills / 'productivity' / 'papercut'
            for skill in (claude, codex):
                (skill / 'agents').mkdir(parents=True)
            (claude / 'SKILL.md').write_text('---\nname: bro\ndisable-model-invocation: true\n---\n', encoding='utf-8')
            (codex / 'SKILL.md').write_text('---\nname: papercut\n---\n', encoding='utf-8')
            (codex / 'agents' / 'openai.yaml').write_text(
                'policy: {allow_implicit_invocation: false} # explicit only\n', encoding='utf-8')

            run = _validate(skills)

        self.assertEqual(1, run.returncode, run.stdout)
        self.assertIn('productivity/bro: SKILL.md sets disable-model-invocation: true, but agents/openai.yaml '
                      'does not set allow_implicit_invocation: false', run.stderr)
        self.assertIn('productivity/papercut: agents/openai.yaml sets allow_implicit_invocation: false, but '
                      'SKILL.md does not set disable-model-invocation: true', run.stderr)


if __name__ == '__main__':
    unittest.main()
